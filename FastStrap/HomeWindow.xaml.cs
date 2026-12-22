using System;
using System.Windows;

namespace FastStrap;

public partial class HomeWindow : Window
{
    readonly Settings _s;

    public HomeWindow(Settings s)
    {
        _s = s;
        InitializeComponent();
        Theme.DarkTitleBar(this);
        VersionText.Text = F("Version {0}", Updater.CurrentVersionText);

        LaunchBtn.Click += (_, _) => StartLaunch();
        SettingsBtn.Click += (_, _) =>
        {
            var w = new SettingsWindow(_s) { Owner = this };
            w.ShowDialog();
            ShowProfiles(); // profiles may have been added, removed or changed
            if (w.LaunchRequested) StartLaunch();
        };
        Closed += (_, _) => App.Quit();
        ShowProfiles();
        AboutLink.MouseLeftButtonUp += (_, _) => new AboutWindow { Owner = this }.Show();
    }

    void ShowProfiles()
    {
        ProfileChips.Children.Clear();
        ProfileStatus.Text = "";
        var names = Profiles.List();
        if (names.Length == 0)
        {
            ProfileStatus.Text = T("None yet. Make one in Configure settings > Profiles.");
            return;
        }
        // the active profile only counts while the settings still match it
        if (_s.ActiveProfile != "" && !Profiles.Matches(_s.ActiveProfile, _s)) { _s.ActiveProfile = ""; _s.Save(); }

        foreach (var name in names)
        {
            var chip = new System.Windows.Controls.RadioButton
            {
                Content = name, GroupName = "homeProfile", Style = (Style)FindResource("Seg"),
                IsChecked = name == _s.ActiveProfile, Margin = new Thickness(0, 0, 6, 6)
            };
            chip.Checked += (_, _) =>
            {
                ProfileStatus.Text = Profiles.Activate(name, _s)
                    ? F("Switched to {0}.", name) + (System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta").Length > 0
                        ? " " + T("Restart Roblox for graphics changes.") : "")
                    : F("Couldn't load {0}.", name);
            };
            ProfileChips.Children.Add(chip);
        }
    }

    void StartLaunch()
    {
        Hide();
        new LaunchWindow(_s, null).ShowDialog();
        if (_s.CloseAfterLaunch) Close();
        else Show();
    }
}
