using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Shell;

namespace FastStrap;

public partial class LaunchWindow : Window
{
    readonly Settings _s;
    readonly string? _uri;
    readonly bool _standalone;
    readonly bool _install;

    readonly Stopwatch _clock = Stopwatch.StartNew();
    long _lastBytes;
    double _lastTime, _speed;

    public LaunchWindow(Settings s, string? uri, bool standalone = false)
    {
        _s = s; _uri = uri; _standalone = standalone;
        InitializeComponent();
        Theme.DarkTitleBar(this);

        _install = Bootstrapper.NewestInstalled() == null;
        if (_install) EnterInstallMode(T("Installing Roblox"));
    }

    void EnterInstallMode(string title)
    {
        InstallTitle.Text = title;
        InstallHeader.Visibility = Visibility.Visible;
        DetailText.Visibility = Visibility.Visible;
        DetailText.Text = " ";
        StatusText.Text = T("Getting ready…");
        TaskbarItemInfo.ProgressState = TaskbarItemProgressState.Indeterminate;

        RingSpin.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty,
            new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { RepeatBehavior = RepeatBehavior.Forever });

        var pulse = new DoubleAnimation(1, 1.07, TimeSpan.FromSeconds(0.9))
        {
            AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, pulse);
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, pulse);

        InstallHeader.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(400)));
    }

    async Task ShowInstalled()
    {
        InstallTitle.Text = T("Roblox is installed");
        DetailText.Text = T("All set.");
        StatusText.Text = T("Finishing up…");
        TaskbarItemInfo.ProgressState = TaskbarItemProgressState.None;
        SetBar(100);

        RingSpin.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, null);
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, null);
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, null);
        var fade = TimeSpan.FromMilliseconds(350);
        Ring.BeginAnimation(OpacityProperty, new DoubleAnimation(0, fade));
        DoneRing.BeginAnimation(OpacityProperty, new DoubleAnimation(1, fade));

        var pop = new DoubleAnimation(1, 1.15, TimeSpan.FromMilliseconds(180))
        { AutoReverse = true, EasingFunction = new QuadraticEase() };
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, pop);
        LogoPulse.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, pop);

        await Task.Delay(1000);
    }

    void SetBar(double value)
    {
        value = Math.Clamp(value, 0, 100);
        Bar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty,
            new DoubleAnimation(value, TimeSpan.FromMilliseconds(250)) { EasingFunction = new QuadraticEase() });
        if (_install && TaskbarItemInfo.ProgressState != TaskbarItemProgressState.None)
        {
            TaskbarItemInfo.ProgressState = TaskbarItemProgressState.Normal;
            TaskbarItemInfo.ProgressValue = value / 100;
        }
    }

    void OnProgress(InstallProgress p)
    {
        StatusText.Text = p.Message;
        SetBar(p.Percent);
        if (!_install || p.BytesTotal <= 0) return;

        double now = _clock.Elapsed.TotalSeconds;
        if (now - _lastTime >= 0.5)
        {
            double inst = (p.BytesDone - _lastBytes) / (now - _lastTime);
            _speed = _speed <= 0 ? inst : _speed * 0.7 + inst * 0.3;
            _lastBytes = p.BytesDone; _lastTime = now;
        }

        var text = F("{0} of {1}", Mb(p.BytesDone), Mb(p.BytesTotal));
        if (_speed > 1024 && p.BytesDone < p.BytesTotal)
        {
            text += $"  ·  {_speed / 1048576:0.0} MB/s";
            var left = TimeSpan.FromSeconds((p.BytesTotal - p.BytesDone) / _speed);
            text += "  ·  " + (left.TotalSeconds < 60 ? F("about {0} s left", Math.Max(1, (int)left.TotalSeconds))
                                                   : F("about {0} min left", (int)Math.Ceiling(left.TotalMinutes)));
        }
        DetailText.Text = text;
    }

    static string Mb(long bytes) => $"{bytes / 1048576.0:0.0} MB";

    async Task<bool> UpdateSelfAsync()
    {
        var oldStatus = StatusText.Text;
        StatusText.Text = T("Checking for FastStrap updates…");
        var rel = await Updater.CheckAsync();
        if (rel == null) { StatusText.Text = oldStatus; return false; }

        StatusText.Text = F("Updating FastStrap to {0}…", rel.Version.ToString(3));
        var progress = new Progress<double>(p => SetBar(p));
        var args = _uri != null ? new[] { _uri } : new[] { "--launch" };
        var err = await Updater.InstallAsync(rel, progress, args);
        if (err == "") return true;

        MessageBox.Show(err + "\n\n" + T("Roblox will start with your current FastStrap."), "FastStrap");
        StatusText.Text = oldStatus;
        SetBar(0);
        return false;
    }

    static Process[] RobloxProcesses() => Process.GetProcessesByName("RobloxPlayerBeta");

    protected override async void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        bool cancelled = false;

        if (_s.AutoUpdate && await UpdateSelfAsync()) { Application.Current.Shutdown(); return; }

        try
        {
            var progress = new Progress<InstallProgress>(OnProgress);

            string? dir;
            try
            {
                var version = await Bootstrapper.GetLatestVersionAsync();
                dir = await Bootstrapper.EnsureInstalledAsync(version, progress);
                if (_install) await ShowInstalled();
                Bootstrapper.CleanOldVersions(version);
            }
            catch (Exception) when (Bootstrapper.NewestInstalled() != null)
            {
                StatusText.Text = T("Offline: using installed version…");
                dir = Bootstrapper.NewestInstalled();
            }
            if (dir == null) throw new InvalidOperationException(T("Roblox is not installed."));

            if (_uri == null && RobloxProcesses().Length > 0)
            {
                var r = MessageBox.Show(
                    T("Roblox is already open. Your settings only apply on a fresh start.") + "\n\n" + T("Close Roblox now and relaunch it with your settings?"),
                    "FastStrap", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (r == MessageBoxResult.Cancel) cancelled = true;
                else if (r == MessageBoxResult.Yes)
                {
                    StatusText.Text = T("Closing Roblox…");
                    foreach (var p in RobloxProcesses()) { try { p.Kill(); } catch { } }
                    for (int i = 0; i < 20 && RobloxProcesses().Length > 0; i++) await Task.Delay(250);
                    await Task.Delay(500);
                }
            }

            if (!cancelled)
            {
                StatusText.Text = T("Applying your settings…");
                var err = _s.ApplyAll(dir);
                if (err != "") MessageBox.Show(err, "FastStrap");

                StatusText.Text = T("Launching Roblox…");
                SetBar(100);

                var exe = Path.Combine(dir, "RobloxPlayerBeta.exe");
                if (_s.SkyChoice != "" || Directory.Exists(Path.Combine(Bootstrapper.Root, "SkyOriginal")))
                {
                    var choice = _s.SkyChoice;
                    var skyError = await Skies.PrepareAsync(choice);
                    if (skyError != null) choice = "";
                    if (skyError == null)
                    {
                        var done = new TaskCompletionSource<string?>();
                        var worker = new System.Threading.Thread(() =>
                        {
                            try { done.SetResult(Skies.Apply(dir, choice)); }
                            catch (Exception e) { done.SetResult(e.Message); }
                        });
                        worker.SetApartmentState(System.Threading.ApartmentState.STA);
                        worker.IsBackground = true;
                        worker.Start();
                        skyError = await done.Task;
                    }
                    if (skyError != null) Toast.Show(T("Custom sky"), F("The sky couldn't be applied: {0}", skyError));
                }
                Optimizer.BeforeLaunch(_s, exe);
                var psi = new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = false };
                if (_uri != null) psi.ArgumentList.Add(_uri);
                Process.Start(psi)?.Dispose();
                Optimizer.ApplyToRoblox(_s);
                Optimizer.StartSession(_s);
                Filters.Start(_s);
                GameWatcher.Start(_s, DateTime.Now);
                AfkWarning.Start(_s);
                PlayHelpers.Start(_s);
                Tray.Show();
                await Task.Delay(1500);
                Optimizer.ApplyToRoblox(_s);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, T("FastStrap couldn't launch Roblox"));
        }

        if (_standalone) { Hide(); App.Quit(); } else Close();
    }
}
