using System;
using System.Threading.Tasks;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace FastStrap;

/// Tray icon shown while FastStrap waits in the background for Roblox to close
/// (Optimization, Filters, Discord status or server location are on).
public static class Tray
{
    static Forms.NotifyIcon? _icon;
    static Forms.ToolStripMenuItem? _stopFilters, _restorePlan;
    static DispatcherTimer? _timer;

    static bool AnythingRunning =>
        !Optimizer.Session.IsCompleted || !Filters.Session.IsCompleted || !GameWatcher.Session.IsCompleted;

    /// Call after starting Roblox. Shows the icon while something is running, then removes it.
    public static void Show()
    {
        if (!AnythingRunning) return;
        if (_icon == null)
        {
            _stopFilters = new Forms.ToolStripMenuItem(T("Stop filters"), null, (_, _) => { Filters.StopNow(); Refresh(); });
            _restorePlan = new Forms.ToolStripMenuItem(T("Restore power plan"), null, (_, _) => { Optimizer.RestorePowerPlanNow(); Refresh(); });
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add(new Forms.ToolStripMenuItem(T("FastStrap is running until Roblox closes")) { Enabled = false });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_stopFilters);
            menu.Items.Add(_restorePlan);
            menu.Opening += (_, _) => Refresh();

            System.Drawing.Icon? ico = null;
            try { ico = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!); } catch { }
            _icon = new Forms.NotifyIcon
            {
                Icon = ico ?? System.Drawing.SystemIcons.Application,
                Text = "FastStrap",
                ContextMenuStrip = menu,
                Visible = true
            };
        }
        Refresh();
        _timer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick -= Tick;
        _timer.Tick += Tick;
        _timer.Start();
    }

    static void Tick(object? sender, EventArgs e)
    {
        if (AnythingRunning) { Refresh(); return; }
        Hide();
    }

    static void Refresh()
    {
        if (_stopFilters != null) _stopFilters.Enabled = Filters.Running;
        if (_restorePlan != null) _restorePlan.Enabled = Optimizer.PowerPlanSwitched;
        if (_icon != null)
        {
            var what = new System.Collections.Generic.List<string>();
            if (!Optimizer.Session.IsCompleted) what.Add(T("optimizations"));
            if (Filters.Running) what.Add(T("filter"));
            if (!GameWatcher.Session.IsCompleted) what.Add(T("game status"));
            var text = what.Count > 0 ? F("FastStrap: {0} on", string.Join(", ", what)) : T("FastStrap: running");
            _icon.Text = text.Length > 63 ? text[..63] : text; // Windows limit
        }
    }

    public static void Hide()
    {
        _timer?.Stop();
        if (_icon != null)
        {
            _icon.Visible = false;
            _icon.Dispose();
            _icon = null;
        }
    }
}
