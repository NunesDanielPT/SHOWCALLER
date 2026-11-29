using System.Text.Json.Serialization;

namespace ShowCaller.Core.Models;

/// <summary>Um departamento do evento (Câmaras, Som, Vídeo, Luz...).</summary>
public sealed class Department : Observable
{
    private string _name = "";
    private string _color = "#4FA3FF";

    /// <summary>Identificador estável (sem hífens, para poder ser usado em bindings por indexador).</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = NewId();

    [JsonPropertyName("name")]
    public string Name { get => _name; set => Set(ref _name, value ?? ""); }

    /// <summary>Cor em hexadecimal (#RRGGBB) usada nas saídas e na tabela.</summary>
    [JsonPropertyName("color")]
    public string Color { get => _color; set => Set(ref _color, string.IsNullOrWhiteSpace(value) ? "#4FA3FF" : value); }

    public static string NewId() => Guid.NewGuid().ToString("N")[..12];

    public override string ToString() => Name;

    public static readonly string[] Palette =
    {
        "#4FA3FF", "#FFB020", "#3DDC84", "#FF5C8A", "#B07CFF", "#2ED3C6", "#FF7A45", "#C8D64B", "#8FA1B3"
    };

    public static List<Department> Defaults(bool english)
    {
        string[] names = english
            ? new[] { "Cameras", "Sound", "Video", "Lighting", "Stage" }
            : new[] { "Câmaras", "Som", "Vídeo", "Luz", "Palco" };
        return names.Select((n, i) => new Department { Name = n, Color = Palette[i % Palette.Length] }).ToList();
    }
}
