using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShowCaller.Core.Models;

/// <summary>Um evento: dados gerais, departamentos e alinhamento de cues.</summary>
public sealed class Show : Observable
{
    private string _name = "";
    private string _venue = "";
    private DateTime? _date;

    [JsonPropertyName("format")] public string Format { get; set; } = "showcaller";
    [JsonPropertyName("version")] public int FileVersion { get; set; } = 1;

    [JsonPropertyName("name")] public string Name { get => _name; set => Set(ref _name, value ?? ""); }
    [JsonPropertyName("venue")] public string Venue { get => _venue; set => Set(ref _venue, value ?? ""); }
    [JsonPropertyName("date")] public DateTime? Date { get => _date; set => Set(ref _date, value); }

    /// <summary>Folha ligada (Google Sheets ou ficheiro Excel/CSV) de onde o alinhamento é atualizado.</summary>
    [JsonPropertyName("source")] public string? Source { get; set; }
    /// <summary>Atualizar automaticamente a cada N segundos (0 = só com o botão).</summary>
    [JsonPropertyName("syncSeconds")] public int SyncSeconds { get; set; }

    [JsonPropertyName("departments")]
    public ObservableCollection<Department> Departments { get; set; } = new();

    [JsonPropertyName("cues")]
    public ObservableCollection<Cue> Cues { get; set; } = new();

    public Department? FindDepartment(string idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return null;
        return Departments.FirstOrDefault(d => d.Id == idOrName)
            ?? Departments.FirstOrDefault(d => string.Equals(d.Name.Trim(), idOrName.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Próximo número livre, a seguir ao maior número inteiro existente.</summary>
    public string NextCueNumber()
    {
        int max = 0;
        foreach (var c in Cues)
        {
            var digits = new string(c.Number.TakeWhile(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var n) && n > max) max = n;
        }
        return (max + 1).ToString();
    }

    public static Show CreateNew(bool english)
    {
        var s = new Show { Name = english ? "New event" : "Novo evento", Date = DateTime.Today };
        foreach (var d in Department.Defaults(english)) s.Departments.Add(d);
        return s;
    }

    // ---------- Ficheiro .showcaller (JSON) ----------

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public void Save(string path)
    {
        var json = JsonSerializer.Serialize(this, JsonOptions);
        // escrita atómica: nunca deixar um ficheiro meio escrito se algo falhar
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, json);
        if (File.Exists(path))
        {
            File.Copy(path, path + ".bak", overwrite: true);
            File.Replace(tmp, path, null);
        }
        else File.Move(tmp, path);
    }

    public static Show Load(string path)
    {
        var json = File.ReadAllText(path);
        var show = JsonSerializer.Deserialize<Show>(json, JsonOptions)
                   ?? throw new InvalidDataException("Ficheiro vazio ou inválido.");
        show.Departments ??= new();
        show.Cues ??= new();
        return show;
    }
}
