using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using ShowCaller.Control;
using ShowCaller.Core.Util;
using ShowCaller.Core.Web;
using static ShowCaller.Dialogs.Ui;

namespace ShowCaller.Dialogs;

internal sealed class SettingsHooks
{
    public required Action<Action<int, int, int>?> SetMidiListener { get; init; }
    public required Action OpenOutputs { get; init; }
    public required Func<Task> CheckUpdates { get; init; }
}

/// <summary>
/// Definições: Geral · Rede · MIDI · Saídas · Atalhos · Atualizações · Como usar · Novidades · Sobre.
/// </summary>
internal static class SettingsWindow
{
    public static bool Show(Window owner, AppSettings s, SettingsHooks hooks, string? tab = null)
    {
        bool applied = false;
        var win = Dialog(T("set.title"), 820, 620, owner);
        var tabs = new TabControl { Margin = new Thickness(8) };

        TabItem AddTab(string key, UIElement content)
        {
            var t = new TabItem { Header = T(key), Tag = key, Content = Scroll(content) };
            tabs.Items.Add(t);
            return t;
        }

        // ---------- Geral ----------
        var general = VStack();
        var lang = new ComboBox { Width = 200, HorizontalAlignment = HorizontalAlignment.Left };
        lang.Items.Add(new ComboBoxItem { Content = "Português", Tag = "pt" });
        lang.Items.Add(new ComboBoxItem { Content = "English", Tag = "en" });
        lang.SelectedIndex = s.Language == "en" ? 1 : 0;
        general.Children.Add(Row(T("set.language"), lang));
        general.Children.Add(Text(T("set.languageRestart"), 12, dim: true));
        var standby = Box(s.StandbySeconds.ToString(), 80); standby.HorizontalAlignment = HorizontalAlignment.Left;
        general.Children.Add(Row(T("set.standby"), standby));
        var upcoming = Box(s.UpcomingCount.ToString(), 80); upcoming.HorizontalAlignment = HorizontalAlignment.Left;
        general.Children.Add(Row(T("set.upcoming"), upcoming));
        var autosave = Box(s.AutosaveMinutes.ToString(), 80); autosave.HorizontalAlignment = HorizontalAlignment.Left;
        general.Children.Add(Row(T("set.autosave"), autosave));
        var debounce = Box(s.GoDebounceMs.ToString(), 80); debounce.HorizontalAlignment = HorizontalAlignment.Left;
        general.Children.Add(Row(T("set.confirmGo"), debounce));
        AddTab("set.general", general);

        // ---------- Rede ----------
        var net = VStack();
        var nic = new ComboBox { Width = 360, HorizontalAlignment = HorizontalAlignment.Left };
        nic.Items.Add(new ComboBoxItem { Content = T("set.nicAll"), Tag = "" });
        foreach (var (iface, addr) in WebServer.LocalAddresses())
            nic.Items.Add(new ComboBoxItem { Content = $"{addr} · {iface}", Tag = addr });
        nic.SelectedIndex = 0;
        for (int i = 0; i < nic.Items.Count; i++)
            if (nic.Items[i] is ComboBoxItem { Tag: string a } && a == s.NetworkAddress) nic.SelectedIndex = i;
        net.Children.Add(Row(T("set.nic"), nic));
        var webOn = Check(T("set.web"), s.WebEnabled);
        net.Children.Add(webOn);
        var webPort = Box(s.WebPort.ToString(), 90); webPort.HorizontalAlignment = HorizontalAlignment.Left;
        net.Children.Add(Row(T("set.webPort"), webPort));
        var webCtl = Check(T("set.webControl"), s.WebAllowControl);
        net.Children.Add(webCtl);
        var pinBox = Box(s.CallerPin ?? "", 120); pinBox.HorizontalAlignment = HorizontalAlignment.Left;
        net.Children.Add(Row(T("set.callerPin"), pinBox));
        var sep = new Border { Height = 1, Margin = new Thickness(0, 14, 0, 14) };
        sep.SetResourceReference(Border.BackgroundProperty, "Line");
        net.Children.Add(sep);
        var oscOn = Check(T("set.osc"), s.OscEnabled);
        net.Children.Add(oscOn);
        var oscPort = Box(s.OscPort.ToString(), 90); oscPort.HorizontalAlignment = HorizontalAlignment.Left;
        net.Children.Add(Row(T("set.oscPort"), oscPort));
        net.Children.Add(Text(T("set.oscHelp"), 12, dim: true));
        var sep2 = new Border { Height = 1, Margin = new Thickness(0, 14, 0, 14) };
        sep2.SetResourceReference(Border.BackgroundProperty, "Line");
        net.Children.Add(sep2);
        var compOn = Check(T("set.companion"), s.CompanionEnabled);
        net.Children.Add(compOn);
        var compHost = Box(s.CompanionHost, 160); compHost.HorizontalAlignment = HorizontalAlignment.Left;
        net.Children.Add(Row(T("set.companionHost"), compHost));
        var compPort = Box(s.CompanionPort.ToString(), 90); compPort.HorizontalAlignment = HorizontalAlignment.Left;
        net.Children.Add(Row(T("set.companionPort"), compPort));
        var compHelp = Text(T("set.companionHelp"), 12, dim: true);
        net.Children.Add(compHelp);
        AddTab("set.network", net);

        // ---------- MIDI ----------
        var midi = VStack();
        var dev = new ComboBox { Width = 360, HorizontalAlignment = HorizontalAlignment.Left };
        dev.Items.Add(new ComboBoxItem { Content = T("set.midiNone"), Tag = "" });
        foreach (var d in MidiInput.Devices()) dev.Items.Add(new ComboBoxItem { Content = d, Tag = d });
        dev.SelectedIndex = 0;
        for (int i = 0; i < dev.Items.Count; i++)
            if (dev.Items[i] is ComboBoxItem { Tag: string n } && n == s.MidiDevice) dev.SelectedIndex = i;
        midi.Children.Add(Row(T("set.midiDevice"), dev));

        MidiBinding? go = s.MidiGo, back = s.MidiBack;
        Button LearnRow(string label, Func<MidiBinding?> get, Action<MidiBinding?> set)
        {
            var value = Text(get()?.ToString() ?? "—", 13, bold: true);
            value.Width = 180;
            var learn = Btn(T("set.learn"), (_, _) =>
            {
                value.Text = T("set.learning");
                hooks.SetMidiListener((status, d1, d2) => win.Dispatcher.InvokeAsync(() =>
                {
                    int type = status & 0xF0;
                    if (type is not (0x90 or 0xB0 or 0xC0)) return;
                    if (type == 0x90 && d2 == 0) return; // nota solta
                    var b = new MidiBinding { Type = type, Channel = status & 0x0F, Data1 = d1 };
                    set(b);
                    value.Text = b.ToString();
                    hooks.SetMidiListener(null);
                }));
            });
            var clear = Btn(T("set.clear"), (_, _) => { set(null); value.Text = "—"; });
            midi.Children.Add(Row(label, HStack(value, learn, clear)));
            return learn;
        }
        LearnRow(T("set.midiGo"), () => go, b => go = b);
        LearnRow(T("set.midiBack"), () => back, b => back = b);
        midi.Children.Add(Text("Escolhe o dispositivo, carrega Aplicar e depois \"Aprender\" · Choose the device, press Apply, then \"Learn\".", 12, dim: true));
        AddTab("set.midi", midi);

        // ---------- Saídas ----------
        var outs = VStack();
        outs.Children.Add(Text(T("out.ndiInfo"), 13));
        outs.Children.Add(new Border { Height = 10 });
        outs.Children.Add(HStack(Btn(T("m.manageOutputs"), (_, _) => hooks.OpenOutputs(), 220)));
        AddTab("set.outputs", outs);

        // ---------- Atalhos ----------
        var sc = VStack();
        var shortcuts = new Dictionary<string, string>(s.Shortcuts);
        Button? capturing = null; string capKey = "";
        foreach (var key in new[] { "go", "back", "gotoSel", "restart", "toggleOutputs" })
        {
            var k = key;
            var b = new Button { Content = Shortcuts.Display(shortcuts.GetValueOrDefault(k)), MinWidth = 200, HorizontalAlignment = HorizontalAlignment.Left };
            b.Click += (_, _) => { capturing = b; capKey = k; b.Content = T("set.press"); };
            sc.Children.Add(Row(T("sc." + k), b));
        }
        win.PreviewKeyDown += (_, e) =>
        {
            if (capturing is null) return;
            var key = Shortcuts.RealKey(e);
            if (Shortcuts.IsModifierOnly(key)) return;
            e.Handled = true;
            if (key == Key.Escape) { capturing.Content = Shortcuts.Display(shortcuts.GetValueOrDefault(capKey)); capturing = null; return; }
            shortcuts[capKey] = Shortcuts.Format(key, Keyboard.Modifiers);
            capturing.Content = Shortcuts.Display(shortcuts[capKey]);
            capturing = null;
        };
        sc.Children.Add(new Border { Height = 10 });
        sc.Children.Add(Btn("↺ " + (Loc.English ? "Defaults" : "Repor de origem"), (_, _) =>
        {
            shortcuts = AppSettings.DefaultShortcuts();
            int i = 0;
            foreach (var child in sc.Children.OfType<Grid>())
            {
                var key = new[] { "go", "back", "gotoSel", "restart", "toggleOutputs" }[i++];
                if (child.Children.OfType<Button>().FirstOrDefault() is { } btn) btn.Content = Shortcuts.Display(shortcuts[key]);
            }
        }, 160));
        AddTab("set.shortcuts", sc);

        // ---------- Atualizações ----------
        var upd = VStack();
        upd.Children.Add(Text("SHOWCALLER " + UpdateChecker.CurrentVersionText, 14, bold: true));
        var checkOn = Check(T("set.checkUpdates"), s.CheckUpdatesOnStartup);
        upd.Children.Add(checkOn);
        upd.Children.Add(HStack(Btn(T("set.checkNow"), async (_, _) => await hooks.CheckUpdates(), 160)));
        AddTab("set.updates", upd);

        // ---------- Como usar / Novidades / Sobre ----------
        var how = VStack(); how.Children.Add(Text(T("howto.text"), 14));
        AddTab("set.howto", how);
        var news = VStack(); news.Children.Add(Text(T("whatsnew.text"), 14));
        AddTab("set.whatsNew", news);

        var about = VStack(24);
        try
        {
            var logo = new System.Windows.Controls.Image
            {
                Source = new BitmapImage(new Uri("pack://application:,,,/Assets/logo.png")),
                Height = 120, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 16),
            };
            about.Children.Add(logo);
        }
        catch { }
        about.Children.Add(Text("SHOWCALLER " + UpdateChecker.CurrentVersionText, 22, bold: true));
        about.Children.Add(Text(T("about.text"), 14));
        AddTab("set.about", about);

        if (tab is not null)
            foreach (TabItem t in tabs.Items)
                if ((string)t.Tag == tab) tabs.SelectedItem = t;

        // ---------- Aplicar ----------
        static int Int(TextBox b, int def, int min, int max) => int.TryParse(b.Text.Trim(), out var v) ? Math.Clamp(v, min, max) : def;

        var apply = Btn(T("set.apply"), (_, _) =>
        {
            s.Language = lang.SelectedItem is ComboBoxItem { Tag: string l } ? l : "pt";
            s.StandbySeconds = Int(standby, 30, 0, 600);
            s.UpcomingCount = Int(upcoming, 3, 0, 8);
            s.AutosaveMinutes = Int(autosave, 2, 0, 60);
            s.GoDebounceMs = Int(debounce, 400, 0, 5000);
            s.NetworkAddress = nic.SelectedItem is ComboBoxItem { Tag: string a } ? a : "";
            s.WebEnabled = webOn.IsChecked == true;
            s.WebPort = Int(webPort, 8080, 1, 65535);
            s.WebAllowControl = webCtl.IsChecked == true;
            s.CallerPin = pinBox.Text.Trim();
            s.CompanionEnabled = compOn.IsChecked == true;
            s.CompanionHost = compHost.Text.Trim().Length > 0 ? compHost.Text.Trim() : "127.0.0.1";
            s.CompanionPort = Int(compPort, 12321, 1, 65535);
            s.OscEnabled = oscOn.IsChecked == true;
            s.OscPort = Int(oscPort, 8000, 1, 65535);
            s.MidiDevice = dev.SelectedItem is ComboBoxItem { Tag: string m } ? m : "";
            s.MidiGo = go;
            s.MidiBack = back;
            s.Shortcuts = shortcuts;
            s.CheckUpdatesOnStartup = checkOn.IsChecked == true;
            s.Save();
            applied = true;
        }, 100);
        var close = Btn(T("common.close"), (_, _) => win.Close());
        close.IsCancel = true;
        win.Closed += (_, _) => hooks.SetMidiListener(null);

        win.Content = Layout(tabs, Footer(apply, close));
        win.ShowDialog();
        return applied;
    }
}
