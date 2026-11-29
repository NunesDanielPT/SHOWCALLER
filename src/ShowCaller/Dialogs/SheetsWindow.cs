using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ShowCaller.Core.Models;
using static ShowCaller.Dialogs.Ui;

namespace ShowCaller.Dialogs;

internal enum SheetsChoice { Cancel, Connect, Disconnect }

/// <summary>Ligar o evento a uma folha do Google Sheets ou a um ficheiro Excel/CSV.</summary>
internal static class SheetsWindow
{
    private static readonly int[] Intervals = { 0, 10, 30, 60, 300 };

    public static SheetsChoice Show(Window owner, Show show)
    {
        var choice = SheetsChoice.Cancel;
        var win = Dialog(T("sh.title"), 720, 460, owner);
        var body = VStack();

        body.Children.Add(Text(T("sh.url"), 13, bold: true));
        var url = Box(show.Source ?? "");
        url.Margin = new Thickness(0, 6, 0, 6);
        body.Children.Add(url);
        var browse = Btn(T("sh.browse"), (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = T("dlg.importFilter") };
            if (dlg.ShowDialog(win) == true) url.Text = dlg.FileName;
        }, 150);
        browse.HorizontalAlignment = HorizontalAlignment.Left;
        body.Children.Add(browse);

        var interval = new ComboBox { Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var sec in Intervals)
            interval.Items.Add(new ComboBoxItem
            {
                Content = sec == 0 ? T("sh.manual") : sec < 60 ? $"{sec} s" : $"{sec / 60} min",
                Tag = sec,
            });
        interval.SelectedIndex = Math.Max(0, Array.IndexOf(Intervals, show.SyncSeconds));
        if (show.Source is null && show.SyncSeconds == 0) interval.SelectedIndex = 2; // 30 s por omissão
        var row = Row(T("sh.interval"), interval, 220);
        row.Margin = new Thickness(0, 14, 0, 10);
        body.Children.Add(row);

        var help = Text(T("sh.help"), 12, dim: true);
        body.Children.Add(help);

        var connect = Btn(T("sh.connect"), (_, _) =>
        {
            if (url.Text.Trim().Length == 0) return;
            show.Source = url.Text.Trim();
            show.SyncSeconds = interval.SelectedItem is ComboBoxItem { Tag: int s } ? s : 0;
            choice = SheetsChoice.Connect;
            win.Close();
        }, 190);
        connect.IsDefault = true;
        var disconnect = Btn(T("sh.disconnect"), (_, _) =>
        {
            show.Source = null;
            show.SyncSeconds = 0;
            choice = SheetsChoice.Disconnect;
            win.Close();
        }, 110);
        disconnect.IsEnabled = show.Source is not null;
        var cancel = Btn(T("common.cancel"), (_, _) => win.Close());
        cancel.IsCancel = true;

        win.Content = Layout(Scroll(body), Footer(connect, disconnect, cancel));
        win.ShowDialog();
        return choice;
    }
}
