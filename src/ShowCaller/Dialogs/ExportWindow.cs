using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ShowCaller.Core.Engine;
using ShowCaller.Core.Models;
using ShowCaller.Export;
using static ShowCaller.Dialogs.Ui;

namespace ShowCaller.Dialogs;

/// <summary>Escolher departamentos e pasta, e gerar um PDF por departamento.</summary>
internal static class ExportWindow
{
    public static void Show(Window owner, Show show, string? lastFolder)
    {
        var win = Dialog(T("m.exportPdf").Replace("_", "").TrimEnd('…'), 460, 520, owner);
        var body = VStack();
        var checks = new List<(CheckBox box, string key)>();

        var all = Check(T("out.general"), true);
        body.Children.Add(all);
        checks.Add((all, OutputKeys.All));
        foreach (var d in show.Departments)
        {
            var c = Check(d.Name, true);
            c.Content = HStack(Swatch(d.Color, 14), Text(d.Name));
            body.Children.Add(c);
            checks.Add((c, d.Id));
        }

        var script = Check(T("exp.script"), true);
        script.Margin = new Thickness(0, 12, 0, 4);
        body.Children.Add(script);
        checks.Add((script, "script"));

        var export = Btn("PDF", (_, _) =>
        {
            var dlg = new OpenFolderDialog { Title = "SHOWCALLER · PDF" };
            if (lastFolder is not null && Directory.Exists(lastFolder)) dlg.InitialDirectory = lastFolder;
            if (dlg.ShowDialog(win) != true) return;
            var folder = dlg.FolderName;
            var done = new List<string>();
            var errors = new List<string>();
            win.Cursor = System.Windows.Input.Cursors.Wait;
            foreach (var (box, key) in checks.Where(c => c.box.IsChecked == true))
            {
                try { done.Add(key == "script" ? PdfExporter.ExportScript(show, folder) : PdfExporter.Export(show, key, folder)); }
                catch (Exception ex) { errors.Add(ex.Message); App.Log("PDF", ex); }
            }
            win.Cursor = null;
            if (errors.Count > 0) Error(win, string.Join("\n", errors));
            if (done.Count > 0)
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true }); } catch { }
                if (App.Settings is { } s) { s.LastExportFolder = folder; s.Save(); }
                win.Close();
            }
        }, 110);
        export.IsDefault = true;
        var cancel = Btn(T("common.cancel"), (_, _) => win.Close());
        cancel.IsCancel = true;
        win.Content = Layout(Scroll(body), Footer(export, cancel));
        win.ShowDialog();
    }
}
