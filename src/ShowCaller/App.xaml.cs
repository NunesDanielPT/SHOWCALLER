using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;
using ShowCaller.Core.Util;

namespace ShowCaller;

public partial class App : Application
{
    public static AppSettings Settings { get; private set; } = new();
    public static string LogPath => Path.Combine(AppSettings.Folder, "showcaller.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        // Um erro inesperado nunca deve fechar a app a meio de um evento: regista e continua.
        DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += (_, a) => Log("FATAL", a.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, a) => { Log("TASK", a.Exception); a.SetObserved(); };

        bool firstRun = !File.Exists(AppSettings.FilePath);
        Settings = AppSettings.Load();
        if (firstRun) Settings.Language = InstallerLanguage() ?? Settings.Language;
        Loc.Language = Settings.Language == "en" ? "en" : "pt";

        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

        base.OnStartup(e);

        // Teste automático: SHOWCALLER.exe --render-preview evento.showcaller pasta_saida
        if (e.Args.Length >= 3 && e.Args[0] == "--render-preview")
        {
            int code = 0;
            try { RenderPreview(e.Args[1], e.Args[2]); }
            catch (Exception ex) { Log("PREVIEW", ex); code = 1; }
            Shutdown(code);
            return;
        }

        var win = new MainWindow();
        MainWindow = win;
        win.Show();
        var file = e.Args.FirstOrDefault(a => a.EndsWith(".showcaller", StringComparison.OrdinalIgnoreCase));
        if (file is not null && File.Exists(file)) win.OpenFile(file);
    }

    private static void RenderPreview(string file, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var show = ShowCaller.Core.Models.Show.Load(file);
        var engine = new ShowCaller.Core.Engine.ShowEngine(show);
        engine.Hub.Labels = Loc.OutputLabels();
        engine.GoTo(Math.Min(2, show.Cues.Count - 1));
        foreach (var d in engine.Hub.Departments)
        {
            var name = d.Key == ShowCaller.Core.Engine.OutputKeys.All ? "geral" : ShowCaller.Export.PdfExporter.SafeFileName(d.Name);
            Outputs.OutputManager.RenderToPng(engine.Hub.Get(d.Key), engine.Hub.Labels, Path.Combine(outDir, name + ".png"));
        }
        ShowCaller.Export.PdfExporter.Export(show, ShowCaller.Core.Engine.OutputKeys.All, outDir);
        if (show.Departments.Count > 0) ShowCaller.Export.PdfExporter.Export(show, show.Departments[0].Id, outDir);
    }

    /// <summary>O instalador guarda o idioma escolhido (pt/en) no registo.</summary>
    private static string? InstallerLanguage()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\SHOWCALLER");
            var v = k?.GetValue("InstallLanguage") as string;
            return v is "pt" or "en" ? v : null;
        }
        catch { return null; }
    }

    private void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log("UI", e.Exception);
        e.Handled = true;
        try
        {
            if (MainWindow is MainWindow mw) mw.ShowStatus("⚠ " + e.Exception.GetBaseException().Message);
        }
        catch { }
    }

    public static void Log(string where, Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.Folder);
            var fi = new FileInfo(LogPath);
            if (fi.Exists && fi.Length > 2_000_000) fi.Delete();
            File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{where}] {ex}\n");
        }
        catch { }
    }
}

/// <summary>Texto traduzido em XAML: Header="{local:Tr m.file}".</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TrExtension : MarkupExtension
{
    public TrExtension() { }
    public TrExtension(string key) => Key = key;
    [ConstructorArgument("key")] public string Key { get; set; } = "";
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Key);
}
