using System.Windows;
using System.Windows.Controls;
using ShowCaller.Core.Engine;
using ShowCaller.Core.Models;
using ShowCaller.Core.Util;
using ShowCaller.Outputs;
using static ShowCaller.Dialogs.Ui;

namespace ShowCaller.Dialogs;

/// <summary>Gerir saídas: HDMI (ecrã inteiro num monitor) ou NDI, cada uma com um departamento.</summary>
internal static class OutputsWindow
{
    public static bool Show(Window owner, AppSettings settings, Show show)
    {
        // trabalha numa cópia; só grava ao aplicar
        var outputs = settings.Outputs.Select(o => new OutputConfig
        {
            Kind = o.Kind, Department = o.Department, Screen = o.Screen, NdiName = o.NdiName, Enabled = o.Enabled,
        }).ToList();
        bool applied = false;

        var win = Dialog(T("out.title"), 1020, 600, owner);
        var body = new DockPanel { Margin = new Thickness(16) };

        var info = Text(T("out.ndiInfo") + (Ndi.Available ? "  ✓" : "  ✗ " + T("status.ndiMissing")), 12, dim: true);
        info.Margin = new Thickness(0, 0, 0, 10);
        DockPanel.SetDock(info, Dock.Top);
        body.Children.Add(info);

        // resolução e fps do NDI
        var res = new ComboBox { Width = 160 };
        foreach (var r in new[] { "1920x1080", "1280x720", "3840x2160" }) res.Items.Add(r);
        res.SelectedItem = $"{settings.NdiWidth}x{settings.NdiHeight}";
        if (res.SelectedIndex < 0) res.SelectedIndex = 0;
        var fps = new ComboBox { Width = 80, Margin = new Thickness(8, 0, 0, 0) };
        foreach (var f in new[] { 5, 10, 25, 30, 50, 60 }) fps.Items.Add(f);
        fps.SelectedItem = settings.NdiFps;
        if (fps.SelectedIndex < 0) fps.SelectedItem = 10;
        var ndiRow = HStack(Text(T("out.resolution") + "  "), res, Text("   " + T("out.fps") + "  "), fps);
        ndiRow.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(ndiRow, Dock.Top);
        body.Children.Add(ndiRow);

        var header = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        var list = new StackPanel();
        foreach (var w in new[] { 90.0, 200, 300, 250, 70, 90 })
        {
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
        }
        string[] heads = { T("out.kind"), T("out.dept"), T("out.screen"), T("out.ndiName"), T("out.enabled"), "" };
        for (int i = 0; i < heads.Length; i++)
        {
            var t = Text(heads[i], 12, bold: true, dim: true);
            Grid.SetColumn(t, i);
            header.Children.Add(t);
        }
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);
        body.Children.Add(Scroll(list));

        var monitors = Monitors.All();
        var deptNames = new List<string> { OutputKeys.All };
        deptNames.AddRange(show.Departments.Select(d => d.Name));
        string DeptLabel(string d) => d == OutputKeys.All ? T("out.general") : d;

        void Rebuild()
        {
            list.Children.Clear();
            foreach (var o in outputs)
            {
                var cfg = o;
                var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                foreach (var w in new[] { 90.0, 200, 300, 250, 70, 90 })
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });

                var kind = new ComboBox { Margin = new Thickness(0, 0, 8, 0) };
                kind.Items.Add("NDI"); kind.Items.Add("HDMI");
                kind.SelectedIndex = cfg.Kind == OutputKind.Ndi ? 0 : 1;

                var dept = new ComboBox { Margin = new Thickness(0, 0, 8, 0) };
                foreach (var d in deptNames) dept.Items.Add(new ComboBoxItem { Content = DeptLabel(d), Tag = d });
                var known = deptNames.FindIndex(d => string.Equals(d, cfg.Department, StringComparison.OrdinalIgnoreCase));
                if (known < 0) { dept.Items.Add(new ComboBoxItem { Content = cfg.Department + " (?)", Tag = cfg.Department }); known = dept.Items.Count - 1; }
                dept.SelectedIndex = known;

                var screen = new ComboBox { Margin = new Thickness(0, 0, 8, 0) };
                foreach (var m in monitors) screen.Items.Add(new ComboBoxItem { Content = m.Label, Tag = m.DeviceName });
                var mi = monitors.FindIndex(m => m.DeviceName == cfg.Screen);
                if (mi < 0 && cfg.Screen.Length > 0) { screen.Items.Add(new ComboBoxItem { Content = cfg.Screen + " (desligado)", Tag = cfg.Screen }); mi = screen.Items.Count - 1; }
                screen.SelectedIndex = mi;

                var ndiName = Box(cfg.NdiName);
                ndiName.Margin = new Thickness(0, 0, 8, 0);
                ndiName.ToolTip = OutputManager.DefaultNdiName(cfg.Department);

                var enabled = new CheckBox { IsChecked = cfg.Enabled, HorizontalAlignment = HorizontalAlignment.Center };
                var remove = Button(T("out.remove"), (_, _) => { outputs.Remove(cfg); Rebuild(); }, 80);

                void Sync()
                {
                    bool hdmi = kind.SelectedIndex == 1;
                    screen.IsEnabled = hdmi;
                    ndiName.IsEnabled = !hdmi;
                }
                kind.SelectionChanged += (_, _) => { cfg.Kind = kind.SelectedIndex == 1 ? OutputKind.Hdmi : OutputKind.Ndi; Sync(); };
                dept.SelectionChanged += (_, _) =>
                {
                    if (dept.SelectedItem is ComboBoxItem { Tag: string d }) { cfg.Department = d; ndiName.ToolTip = OutputManager.DefaultNdiName(d); }
                };
                screen.SelectionChanged += (_, _) => { if (screen.SelectedItem is ComboBoxItem { Tag: string s }) cfg.Screen = s; };
                ndiName.TextChanged += (_, _) => cfg.NdiName = ndiName.Text.Trim();
                enabled.Checked += (_, _) => cfg.Enabled = true;
                enabled.Unchecked += (_, _) => cfg.Enabled = false;
                Sync();

                UIElement[] cells = { kind, dept, screen, ndiName, enabled, remove };
                for (int i = 0; i < cells.Length; i++) { Grid.SetColumn(cells[i], i); g.Children.Add(cells[i]); }
                list.Children.Add(g);
            }
        }
        Rebuild();

        var add = Button("+ " + T("out.add"), (_, _) =>
        {
            outputs.Add(new OutputConfig { Kind = OutputKind.Ndi, Department = OutputKeys.All });
            Rebuild();
        }, 130);
        var allNdi = Button(T("m.ndiAll"), (_, _) =>
        {
            foreach (var d in deptNames)
                if (!outputs.Any(o => o.Kind == OutputKind.Ndi && string.Equals(o.Department, d, StringComparison.OrdinalIgnoreCase)))
                    outputs.Add(new OutputConfig { Kind = OutputKind.Ndi, Department = d });
            Rebuild();
        }, 220);
        var identify = Button(T("out.identify"), (_, _) => OutputManager.IdentifyScreens(), 130);
        var apply = Button(T("set.apply"), (_, _) =>
        {
            settings.Outputs = outputs;
            if (res.SelectedItem is string r && r.Split('x') is [var w, var h] && int.TryParse(w, out var wi) && int.TryParse(h, out var hi))
            { settings.NdiWidth = wi; settings.NdiHeight = hi; }
            if (fps.SelectedItem is int f) settings.NdiFps = f;
            settings.Save();
            applied = true;
            win.Close();
        }, 100);
        apply.IsDefault = true;
        var cancel = Button(T("common.cancel"), (_, _) => win.Close());
        cancel.IsCancel = true;

        win.Content = Layout(body, Footer(add, allNdi, identify, apply, cancel));
        win.ShowDialog();
        return applied;
    }
}
