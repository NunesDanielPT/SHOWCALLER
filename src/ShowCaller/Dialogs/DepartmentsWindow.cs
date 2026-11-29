using System.Windows;
using System.Windows.Controls;
using ShowCaller.Core.Models;
using static ShowCaller.Dialogs.Ui;

namespace ShowCaller.Dialogs;

/// <summary>Editar departamentos do evento: nome, cor, ordem, adicionar e remover.</summary>
internal static class DepartmentsWindow
{
    public static bool Show(Window owner, Show show)
    {
        bool changed = false;
        var win = Dialog(T("dep.title"), 560, 520, owner);
        var list = new StackPanel { Margin = new Thickness(16) };

        void Rebuild()
        {
            list.Children.Clear();
            for (int idx = 0; idx < show.Departments.Count; idx++)
            {
                var d = show.Departments[idx];
                int i = idx;
                var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };

                var swatch = Swatch(d.Color, 24);
                var colors = new ComboBox { Width = 110, Margin = new Thickness(0, 0, 8, 0), IsEditable = true, Text = d.Color };
                foreach (var c in Department.Palette) colors.Items.Add(c);
                colors.SelectionChanged += (_, _) =>
                {
                    if (colors.SelectedItem is string c) { d.Color = c; changed = true; swatch.Background = Swatch(c).Background; }
                };
                colors.LostFocus += (_, _) =>
                {
                    var t = colors.Text.Trim();
                    if (t.StartsWith('#') && (t.Length == 7 || t.Length == 9)) { d.Color = t; changed = true; swatch.Background = Swatch(t).Background; }
                };

                var name = Box(d.Name);
                name.TextChanged += (_, _) => { d.Name = name.Text; changed = true; };

                var up = Button("▲", (_, _) => { if (i > 0) { show.Departments.Move(i, i - 1); changed = true; Rebuild(); } }, 32);
                var down = Button("▼", (_, _) => { if (i < show.Departments.Count - 1) { show.Departments.Move(i, i + 1); changed = true; Rebuild(); } }, 32);
                var del = Button(T("dep.remove"), (_, _) =>
                {
                    if (Ask(win, string.Format(T("dep.removeConfirm"), d.Name)) != MessageBoxResult.Yes) return;
                    foreach (var cue in show.Cues) cue.Values.Remove(d.Id);
                    show.Departments.Remove(d);
                    changed = true;
                    Rebuild();
                }, 80);

                DockPanel.SetDock(swatch, Dock.Left);
                DockPanel.SetDock(colors, Dock.Left);
                DockPanel.SetDock(del, Dock.Right);
                DockPanel.SetDock(down, Dock.Right);
                DockPanel.SetDock(up, Dock.Right);
                row.Children.Add(swatch);
                row.Children.Add(colors);
                row.Children.Add(del);
                row.Children.Add(down);
                row.Children.Add(up);
                name.Margin = new Thickness(0, 0, 8, 0);
                row.Children.Add(name);
                list.Children.Add(row);
            }
        }
        Rebuild();

        var add = Button("+ " + T("dep.add"), (_, _) =>
        {
            show.Departments.Add(new Department
            {
                Name = T("dep.newName"),
                Color = Department.Palette[show.Departments.Count % Department.Palette.Length],
            });
            changed = true;
            Rebuild();
        }, 120);
        var close = Button(T("common.close"), (_, _) => win.Close());
        close.IsDefault = true;
        win.Content = Layout(Scroll(list), Footer(add, close));
        win.ShowDialog();
        return changed;
    }
}
