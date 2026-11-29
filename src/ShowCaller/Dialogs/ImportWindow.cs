using System.Data;
using System.Windows;
using System.Windows.Controls;
using ShowCaller.Core.Import;
using ShowCaller.Core.Models;
using static ShowCaller.Dialogs.Ui;

namespace ShowCaller.Dialogs;

/// <summary>
/// Importar alinhamento: mostra as colunas detetadas, permite corrigir o papel de cada uma
/// e pré-visualizar antes de importar.
/// </summary>
internal static class ImportWindow
{
    public static ImportResult? Show(Window owner, Show show, List<string[]> rows)
    {
        if (rows.Count == 0) { Info(owner, T("dlg.importEmpty")); return null; }

        var cols = ShowImporter.GuessColumns(rows, show, out var hasHeader);
        ImportResult? result = null;

        var win = Dialog(T("imp.title"), 980, 640, owner);
        var root = new DockPanel { Margin = new Thickness(16) };

        var headerCheck = Check(T("imp.header"), hasHeader);
        DockPanel.SetDock(headerCheck, Dock.Top);
        root.Children.Add(headerCheck);

        var colTitle = Text(T("imp.columns"), 14, bold: true);
        colTitle.Margin = new Thickness(0, 10, 0, 6);
        DockPanel.SetDock(colTitle, Dock.Top);
        root.Children.Add(colTitle);

        var colPanel = new WrapPanel();
        var colScroll = new ScrollViewer { Content = colPanel, MaxHeight = 170, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(colScroll, Dock.Top);
        root.Children.Add(colScroll);

        var prevTitle = Text(T("imp.preview"), 14, bold: true);
        prevTitle.Margin = new Thickness(0, 12, 0, 6);
        DockPanel.SetDock(prevTitle, Dock.Top);
        root.Children.Add(prevTitle);

        var grid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = true, CanUserSortColumns = false };
        root.Children.Add(grid);

        var roles = Enum.GetValues<ColumnRole>();

        void BuildColumns()
        {
            colPanel.Children.Clear();
            var header = hasHeader ? rows[0] : Array.Empty<string>();
            foreach (var c in cols)
            {
                var name = c.Index < header.Length && header[c.Index].Length > 0 ? header[c.Index] : $"#{c.Index + 1}";
                var combo = new ComboBox { Width = 150 };
                foreach (var r in roles) combo.Items.Add(new ComboBoxItem { Content = T("role." + r), Tag = r });
                combo.SelectedIndex = Array.IndexOf(roles, c.Role);
                var col = c;
                combo.SelectionChanged += (_, _) =>
                {
                    if (combo.SelectedItem is ComboBoxItem { Tag: ColumnRole role }) { col.Role = role; RefreshPreview(); }
                };
                var box = new StackPanel { Margin = new Thickness(0, 0, 12, 10), Width = 160 };
                box.Children.Add(Text(name, 12, bold: true));
                box.Children.Add(combo);
                colPanel.Children.Add(box);
            }
        }

        void RefreshPreview()
        {
            var table = new DataTable();
            var header = hasHeader ? rows[0] : Array.Empty<string>();
            foreach (var c in cols)
            {
                var name = c.Index < header.Length && header[c.Index].Length > 0 ? header[c.Index] : $"#{c.Index + 1}";
                var colName = $"{name} → {T("role." + c.Role)}";
                while (table.Columns.Contains(colName)) colName += " ";
                table.Columns.Add(colName);
            }
            foreach (var r in rows.Skip(hasHeader ? 1 : 0).Take(60))
            {
                var dr = table.NewRow();
                for (int i = 0; i < cols.Count; i++) dr[i] = cols[i].Index < r.Length ? r[cols[i].Index] : "";
                table.Rows.Add(dr);
            }
            grid.ItemsSource = table.DefaultView;
        }

        headerCheck.Checked += (_, _) =>
        {
            hasHeader = true;
            cols = Enumerable.Range(0, rows.Max(r => r.Length)).Select(i =>
            {
                var h = i < rows[0].Length ? rows[0][i] : "";
                var role = ShowImporter.Guess(h, show);
                if (role == ColumnRole.Department && h.Trim().Length == 0) role = ColumnRole.Ignore;
                return new ColumnMap { Index = i, Header = h, Role = role };
            }).ToList();
            BuildColumns(); RefreshPreview();
        };
        headerCheck.Unchecked += (_, _) =>
        {
            hasHeader = false;
            var defaults = new[] { ColumnRole.Start, ColumnRole.Duration, ColumnRole.Title, ColumnRole.Speaker };
            cols = Enumerable.Range(0, rows.Max(r => r.Length))
                .Select(i => new ColumnMap { Index = i, Header = $"#{i + 1}", Role = i < defaults.Length ? defaults[i] : ColumnRole.Notes }).ToList();
            BuildColumns(); RefreshPreview();
        };

        BuildColumns();
        RefreshPreview();

        var ok = Button(T("imp.ok"), (_, _) =>
        {
            result = ShowImporter.Import(rows, show, cols, hasHeader);
            win.DialogResult = true;
        }, 110);
        ok.IsDefault = true;
        var cancel = Button(T("imp.cancel"), (_, _) => win.DialogResult = false);
        cancel.IsCancel = true;

        win.Content = Layout(root, Footer(ok, cancel));
        return win.ShowDialog() == true ? result : null;
    }
}
