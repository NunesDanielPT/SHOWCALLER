using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShowCaller.Core.Util;

public enum OutputKind { Hdmi, Ndi }

public sealed class OutputConfig
{
    public OutputKind Kind { get; set; } = OutputKind.Ndi;
    /// <summary>"all" ou o NOME do departamento (o nome sobrevive entre eventos diferentes).</summary>
    public string Department { get; set; } = "all";
    /// <summary>Nome do ecrã do Windows (\\.\DISPLAY2) para HDMI.</summary>
    public string Screen { get; set; } = "";
    public string NdiName { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class MidiBinding
{
    /// <summary>0x90 = nota, 0xB0 = CC, 0xC0 = program change.</summary>
    public int Type { get; set; }
    public int Channel { get; set; }
    public int Data1 { get; set; }

    public bool Matches(int status, int data1, int data2)
    {
        int type = status & 0xF0, ch = status & 0x0F;
        if (ch != Channel || type != Type) return false;
        return type switch
        {
            0x90 => data1 == Data1 && data2 > 0,
            0xB0 => data1 == Data1 && data2 >= 64,
            0xC0 => data1 == Data1,
            _ => false,
        };
    }

    public override string ToString() => Type switch
    {
        0x90 => $"Note {Data1} · ch {Channel + 1}",
        0xB0 => $"CC {Data1} · ch {Channel + 1}",
        0xC0 => $"PC {Data1} · ch {Channel + 1}",
        _ => "—",
    };
}

/// <summary>Definições da máquina (não do evento), em %AppData%\SHOWCALLER\settings.json.</summary>
public sealed class AppSettings
{
    public string Language { get; set; } = "pt";
    public bool CheckUpdatesOnStartup { get; set; } = true;
    public int StandbySeconds { get; set; } = 30;
    public int UpcomingCount { get; set; } = 3;
    public int AutosaveMinutes { get; set; } = 2;
    public int GoDebounceMs { get; set; } = 400;

    /// <summary>IP da placa de rede a usar (vazio = todas).</summary>
    public string NetworkAddress { get; set; } = "";
    public bool WebEnabled { get; set; } = true;
    public int WebPort { get; set; } = 8080;
    public bool WebAllowControl { get; set; }
    /// <summary>PIN pedido na vista do Show Caller (browser) antes de deixar fazer GO/BACK. Vazio = sem PIN.</summary>
    public string CallerPin { get; set; } = "";
    /// <summary>Enviar o estado (cue no ar, próxima, tempo) para variáveis do Companion por OSC.</summary>
    public bool CompanionEnabled { get; set; }
    public string CompanionHost { get; set; } = "127.0.0.1";
    public int CompanionPort { get; set; } = 12321;
    public bool OscEnabled { get; set; } = true;
    public int OscPort { get; set; } = 8000;

    public string MidiDevice { get; set; } = "";
    public MidiBinding? MidiGo { get; set; }
    public MidiBinding? MidiBack { get; set; }

    public int NdiWidth { get; set; } = 1920;
    public int NdiHeight { get; set; } = 1080;
    public int NdiFps { get; set; } = 10;
    public bool OutputsOn { get; set; } = true;
    public bool ShowScriptPanel { get; set; } = true;
    public double ScriptFontSize { get; set; } = 22;
    public List<OutputConfig> Outputs { get; set; } = new();

    /// <summary>Nome da tecla WPF (System.Windows.Input.Key) + modificadores, ex.: "Space", "Ctrl+G".</summary>
    public Dictionary<string, string> Shortcuts { get; set; } = DefaultShortcuts();

    public List<string> RecentFiles { get; set; } = new();
    public string? LastExportFolder { get; set; }

    public static Dictionary<string, string> DefaultShortcuts() => new()
    {
        ["go"] = "Space",
        ["back"] = "Back",
        ["gotoSel"] = "Ctrl+G",
        ["toggleOutputs"] = "F11",
        ["restart"] = "Ctrl+R",
    };

    [JsonIgnore]
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SHOWCALLER");
    [JsonIgnore]
    public static string FilePath => Path.Combine(Folder, "settings.json");

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json);
                if (s is not null)
                {
                    foreach (var (k, v) in DefaultShortcuts())
                        s.Shortcuts.TryAdd(k, v);
                    return s;
                }
            }
        }
        catch { /* definições corrompidas: usa as de origem */ }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch { }
    }

    public void AddRecent(string path)
    {
        RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, path);
        if (RecentFiles.Count > 8) RecentFiles.RemoveRange(8, RecentFiles.Count - 8);
    }
}
