using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading.Tasks;

namespace FastStrap;

/// Updates FastStrap itself from GitHub Releases.
///
/// To release an update: raise <Version> in FastStrap.csproj, publish, then create a GitHub
/// release tagged v + that version (e.g. v1.3.0) with FastStrap.exe attached. Everyone gets
/// it the next time they launch Roblox.
public static class Updater
{
    /// The only place updates are taken from.
    public const string Repo = "faststrapped/FastStrap";
    const string AssetName = "FastStrap.exe";

    public static Version CurrentVersion
    {
        get
        {
            var v = Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }
    }

    public static string CurrentVersionText => CurrentVersion.ToString(3);

    public record Release(Version Version, string Url, long Size, string? Sha256);

    static readonly HttpClient Http = MakeHttp();
    static HttpClient MakeHttp()
    {
        var h = new HttpClient();
        h.DefaultRequestHeaders.UserAgent.ParseAdd("FastStrap/" + CurrentVersionText);
        h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return h;
    }

    /// No updates while running from Visual Studio, or from a non-published build.
    static bool CanUpdate =>
        !Debugger.IsAttached &&
        Environment.ProcessPath is string p &&
        Path.GetFileName(p).Equals(AssetName, StringComparison.OrdinalIgnoreCase) &&
        CurrentVersion > new Version(0, 0, 0);

    /// Returns a newer release, or null (up to date, offline, GitHub slow: never throws, gives up after a few seconds).
    public static async Task<Release?> CheckAsync(int timeoutMs = 4000)
    {
        if (!CanUpdate) return null;
        try
        {
            using var cts = new System.Threading.CancellationTokenSource(timeoutMs);
            var json = await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest", cts.Token);
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;

            var tag = r.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest)) return null;
            latest = new Version(latest.Major, latest.Minor, Math.Max(0, latest.Build));
            if (latest <= CurrentVersion) return null;

            foreach (var a in r.GetProperty("assets").EnumerateArray())
            {
                if (!string.Equals(a.GetProperty("name").GetString(), AssetName, StringComparison.OrdinalIgnoreCase)) continue;
                var url = a.GetProperty("browser_download_url").GetString() ?? "";
                // only ever download from this repository's own release files
                if (!url.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.OrdinalIgnoreCase)) return null;
                string? sha = null;
                if (a.TryGetProperty("digest", out var d) && d.GetString() is string ds &&
                    ds.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    sha = ds[7..].ToLowerInvariant();
                return new Release(latest, url, a.GetProperty("size").GetInt64(), sha);
            }
            return null; // release without FastStrap.exe attached
        }
        catch { return null; }
    }

    /// Downloads, checks, swaps the exe and starts the new version with the given arguments.
    /// Returns "" on success (the caller should then exit), otherwise why it didn't update.
    public static async Task<string> InstallAsync(Release rel, IProgress<double> progress, string[] args)
    {
        var exe = Environment.ProcessPath!;
        var dir = Path.GetDirectoryName(exe)!;
        var newExe = Path.Combine(dir, "FastStrap.new.exe");
        var oldExe = Path.Combine(dir, "FastStrap.old.exe");
        try
        {
            // 1. download
            using (var resp = await Http.GetAsync(rel.Url, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                await using var src = await resp.Content.ReadAsStreamAsync();
                await using var dst = new FileStream(newExe, FileMode.Create, FileAccess.Write, FileShare.None);
                var buf = new byte[81920];
                long got = 0;
                int n;
                while ((n = await src.ReadAsync(buf)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n));
                    got += n;
                    if (rel.Size > 0) progress.Report(got * 100.0 / rel.Size);
                }
            }

            // 2. check it's exactly the file GitHub has on record
            if (new FileInfo(newExe).Length != rel.Size) return Fail(newExe, T("the download was incomplete"));
            if (rel.Sha256 != null)
            {
                await using var fs = File.OpenRead(newExe);
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(fs)).ToLowerInvariant();
                if (hash != rel.Sha256) return Fail(newExe, T("the download didn't match GitHub's checksum"));
            }

            // 3. if this FastStrap is code-signed, only accept an update signed by the same certificate
            var mine = SignerOf(exe);
            if (mine != null)
            {
                var theirs = SignerOf(newExe);
                if (theirs == null || theirs.GetPublicKeyString() != mine.GetPublicKeyString() || !IsValidlySigned(newExe))
                    return Fail(newExe, T("the update isn't signed by the same publisher"));
            }

            // 4. swap: a running exe can't be overwritten, but it can be renamed
            File.Move(exe, oldExe, overwrite: true);
            try { File.Move(newExe, exe); }
            catch { File.Move(oldExe, exe, overwrite: true); throw; }

            // 5. start the new version, carrying on with the same launch
            var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = dir };
            foreach (var a in args) psi.ArgumentList.Add(a);
            psi.ArgumentList.Add("--updated");
            Process.Start(psi)?.Dispose();
            return "";
        }
        catch (UnauthorizedAccessException)
        {
            return Fail(newExe, T("FastStrap's folder is read-only. Move FastStrap.exe to a folder you own, like Documents"));
        }
        catch (Exception ex) { return Fail(newExe, ex.Message); }
    }

    static string Fail(string newExe, string why)
    {
        try { File.Delete(newExe); } catch { }
        return F("Couldn't update FastStrap: {0}.", why);
    }

    /// At startup: remove what the last update left behind.
    public static void CleanUp()
    {
        try
        {
            var dir = Path.GetDirectoryName(Environment.ProcessPath!)!;
            foreach (var f in new[] { "FastStrap.old.exe", "FastStrap.new.exe" })
            {
                var p = Path.Combine(dir, f);
                if (File.Exists(p)) try { File.Delete(p); } catch { /* still closing, next time */ }
            }
        }
        catch { }
    }

    // ---- code signing (only used if you sign FastStrap.exe)

    static X509Certificate? SignerOf(string file)
    {
        // Marked obsolete, but X509CertificateLoader can't read the signature inside an .exe,
        // so this is still the right call here.
#pragma warning disable SYSLIB0057
        try { return X509Certificate.CreateFromSignedFile(file); }
#pragma warning restore SYSLIB0057
        catch { return null; } // not signed
    }

    // Asks Windows whether the file's signature is intact and trusted.
    static bool IsValidlySigned(string file)
    {
        var fileInfo = new WINTRUST_FILE_INFO
        {
            cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
            pcwszFilePath = file,
        };
        var pFile = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            Marshal.StructureToPtr(fileInfo, pFile, false);
            var data = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                dwUIChoice = 2,            // no UI
                fdwRevocationChecks = 0,
                dwUnionChoice = 1,         // file
                pFile = pFile,
                dwStateAction = 0,
                dwProvFlags = 0x80,        // revocation check off for the chain (works offline)
            };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
            return WinVerifyTrust(new IntPtr(-1), ref action, ref data) == 0;
        }
        catch { return false; }
        finally
        {
            Marshal.DestroyStructure<WINTRUST_FILE_INFO>(pFile);
            Marshal.FreeHGlobal(pFile);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
    static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref WINTRUST_DATA data);
}
