using System;
using System.Collections.Generic;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace FastStrap;

/// Minimal Discord Rich Presence client (Discord's local IPC pipe, the same way the
/// official SDK talks to the Discord app). Nothing here touches Roblox.
public sealed class DiscordRpc : IDisposable
{
    /// Your Discord application's ID. Create one at https://discord.com/developers/applications
    /// (the app's name is what Discord shows as "Playing ..."), then paste its Application ID here.
    /// While this is empty, the Discord option is greyed out in Settings.
    public const string AppId = "1584762244028436604";

    public static bool Available => AppId.Length > 0;

    NamedPipeClientStream? _pipe;
    readonly SemaphoreSlim _lock = new(1, 1);

    async Task<bool> ConnectAsync()
    {
        if (_pipe is { IsConnected: true }) return true;
        _pipe?.Dispose();
        _pipe = null;
        for (int i = 0; i < 10; i++)
        {
            var p = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await p.ConnectAsync(300);
                _pipe = p;
                await SendAsync(0, new { v = 1, client_id = AppId });   // handshake
                await ReadAsync();                                       // READY
                return true;
            }
            catch { p.Dispose(); _pipe = null; }
        }
        return false; // Discord isn't running
    }

    /// activity = null clears the status.
    public async Task SetActivityAsync(Dictionary<string, object?>? activity)
    {
        if (!Available) return;
        await _lock.WaitAsync();
        try
        {
            if (!await ConnectAsync()) return;
            await SendAsync(1, new
            {
                cmd = "SET_ACTIVITY",
                args = new { pid = Environment.ProcessId, activity },
                nonce = Guid.NewGuid().ToString()
            });
            await ReadAsync();
        }
        catch { _pipe?.Dispose(); _pipe = null; }
        finally { _lock.Release(); }
    }

    async Task SendAsync(int op, object payload)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(payload);
        var frame = new byte[8 + json.Length];
        BitConverter.TryWriteBytes(frame.AsSpan(0, 4), op);
        BitConverter.TryWriteBytes(frame.AsSpan(4, 4), json.Length);
        json.CopyTo(frame, 8);
        await _pipe!.WriteAsync(frame);
        await _pipe.FlushAsync();
    }

    // Discord answers every command; read the answer so the pipe never fills up.
    async Task ReadAsync()
    {
        using var cts = new CancellationTokenSource(3000);
        var header = new byte[8];
        await _pipe!.ReadExactlyAsync(header, cts.Token);
        int len = BitConverter.ToInt32(header, 4);
        if (len > 0 && len < (1 << 20)) await _pipe.ReadExactlyAsync(new byte[len], cts.Token);
    }

    public void Dispose()
    {
        _pipe?.Dispose();
        _pipe = null;
    }
}
