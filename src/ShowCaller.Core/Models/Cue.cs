using System.Text.Json.Serialization;
using ShowCaller.Core.Util;

namespace ShowCaller.Core.Models;

public enum CueState { Upcoming, Next, Live, Done }

/// <summary>Um momento do alinhamento do evento, com as indicações de cada departamento.</summary>
public sealed class Cue : Observable
{
    private string _number = "";
    private string _title = "";
    private string _speaker = "";
    private string _notes = "";
    private string _script = "";
    private TimeSpan? _plannedStart;
    private TimeSpan _duration = TimeSpan.FromMinutes(5);
    private bool _autoFollow;

    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Número da cue ("17", "17.5", "A3").</summary>
    [JsonPropertyName("number")]
    public string Number { get => _number; set => Set(ref _number, value?.Trim() ?? ""); }

    /// <summary>Momento do alinhamento: "Abertura de sessão", "Keynote"...</summary>
    [JsonPropertyName("title")]
    public string Title { get => _title; set => Set(ref _title, value ?? ""); }

    /// <summary>Orador / responsável.</summary>
    [JsonPropertyName("speaker")]
    public string Speaker { get => _speaker; set => Set(ref _speaker, value ?? ""); }

    [JsonPropertyName("notes")]
    public string Notes { get => _notes; set => Set(ref _notes, value ?? ""); }

    /// <summary>Guião / cartão: o que o orador ou apresentador vai dizer neste momento.</summary>
    [JsonPropertyName("script")]
    public string Script { get => _script; set => Set(ref _script, value ?? ""); }

    /// <summary>Hora prevista no alinhamento (hora do dia). Opcional.</summary>
    [JsonPropertyName("plannedStart")]
    public TimeSpan? PlannedStart
    {
        get => _plannedStart;
        set { if (Set(ref _plannedStart, value)) Raise(nameof(PlannedStartText)); }
    }

    [JsonPropertyName("duration")]
    public TimeSpan Duration
    {
        get => _duration;
        set
        {
            var v = value < TimeSpan.Zero ? TimeSpan.Zero : value;
            if (Set(ref _duration, v)) Raise(nameof(DurationText));
        }
    }

    /// <summary>Quando a duração acaba, avança automaticamente para a cue seguinte.</summary>
    [JsonPropertyName("autoFollow")]
    public bool AutoFollow { get => _autoFollow; set => Set(ref _autoFollow, value); }

    [JsonIgnore]
    public DeptValues Values { get; private set; } = new();

    [JsonPropertyName("values")]
    public Dictionary<string, string> ValuesData
    {
        get => Values.Data;
        set => Values = new DeptValues(value);
    }

    // ---------- Texto editável na tabela ----------

    [JsonIgnore]
    public string PlannedStartText
    {
        get => _plannedStart is { } t ? TimeFormat.ClockShort(t) : "";
        set
        {
            if (string.IsNullOrWhiteSpace(value)) PlannedStart = null;
            else if (TimeParse.TryClock(value, out var t)) PlannedStart = t;
            Raise();
        }
    }

    [JsonIgnore]
    public string DurationText
    {
        get => TimeFormat.Duration(_duration);
        set
        {
            if (TimeParse.TryDuration(value, out var d)) Duration = d;
            Raise();
        }
    }

    // ---------- Estado calculado pelo motor (não é guardado) ----------

    private CueState _state;
    private string _projectedText = "";
    private string _deltaText = "";
    private int _deltaSign;

    [JsonIgnore] public CueState State { get => _state; internal set => Set(ref _state, value); }

    /// <summary>Hora prevista real (projeção com base no andamento atual).</summary>
    [JsonIgnore] public string ProjectedText { get => _projectedText; internal set => Set(ref _projectedText, value); }

    /// <summary>Diferença face ao alinhamento ("+04:10" atrasado, "-01:00" adiantado).</summary>
    [JsonIgnore] public string DeltaText { get => _deltaText; internal set => Set(ref _deltaText, value); }

    /// <summary>1 = atrasado, -1 = adiantado, 0 = a horas / sem hora prevista.</summary>
    [JsonIgnore] public int DeltaSign { get => _deltaSign; internal set => Set(ref _deltaSign, value); }

    public Cue Clone()
    {
        var c = new Cue
        {
            Number = Number, Title = Title, Speaker = Speaker, Notes = Notes, Script = Script,
            PlannedStart = PlannedStart, Duration = Duration, AutoFollow = AutoFollow
        };
        c.Values = Values.Clone();
        return c;
    }
}
