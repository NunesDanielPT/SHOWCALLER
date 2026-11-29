namespace ShowCaller.Core.Engine;

/// <summary>Chave da saída geral (todos os departamentos).</summary>
public static class OutputKeys
{
    public const string All = "all";
}

public sealed record DeptLine(string Name, string Color, string Value);

public sealed record CueInfo(
    string Number,
    string Title,
    string Speaker,
    string Notes,
    string PlannedText,
    string ProjectedText,
    string DeltaText,
    int DeltaSign,
    string DurationText,
    string Instruction,
    IReadOnlyList<DeptLine> Departments,
    string Script = "");

/// <summary>
/// Fotografia imutável do estado do espetáculo para uma saída (departamento ou geral).
/// É lida pelas saídas HDMI/NDI e pelo servidor web — nunca é alterada depois de criada.
/// </summary>
public sealed record OutputSnapshot
{
    public string Key { get; init; } = OutputKeys.All;
    public string DeptName { get; init; } = "";
    public string DeptColor { get; init; } = "#FFFFFF";
    public string ShowName { get; init; } = "";
    public string Clock { get; init; } = "";
    public bool Running { get; init; }
    public bool Ended { get; init; }
    public CueInfo? Live { get; init; }
    public CueInfo? Next { get; init; }
    public IReadOnlyList<CueInfo> Upcoming { get; init; } = Array.Empty<CueInfo>();
    public string Elapsed { get; init; } = "";
    public string Remaining { get; init; } = "";
    public double Progress { get; init; }
    public bool Overrun { get; init; }
    /// <summary>Faltam poucos segundos: departamentos devem estar em standby para a próxima.</summary>
    public bool Standby { get; init; }
    public string ShowDelay { get; init; } = "";
    public int ShowDelaySign { get; init; }
    /// <summary>Aumenta a cada GO/BACK — as saídas usam-no para piscar.</summary>
    public long GoSequence { get; init; }
}

public sealed record DeptRef(string Key, string Name, string Color);

/// <summary>Ponto de leitura thread-safe dos snapshots publicados pelo motor.</summary>
public sealed class SnapshotHub
{
    private volatile IReadOnlyDictionary<string, OutputSnapshot> _snapshots =
        new Dictionary<string, OutputSnapshot>();
    private volatile IReadOnlyList<DeptRef> _departments = Array.Empty<DeptRef>();
    private volatile IReadOnlyDictionary<string, string> _labels = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, OutputSnapshot> Snapshots => _snapshots;
    public IReadOnlyList<DeptRef> Departments => _departments;
    /// <summary>Textos das saídas no idioma da app (NO AR / ON AIR...).</summary>
    public IReadOnlyDictionary<string, string> Labels { get => _labels; set => _labels = value; }

    public event Action? Published;

    internal void Publish(IReadOnlyDictionary<string, OutputSnapshot> snaps, IReadOnlyList<DeptRef> depts)
    {
        _snapshots = snaps;
        _departments = depts;
        Published?.Invoke();
    }

    public OutputSnapshot Get(string key)
    {
        var s = _snapshots;
        if (s.TryGetValue(key, out var v)) return v;
        // aceita também o nome do departamento
        foreach (var d in _departments)
            if (string.Equals(d.Name, key, StringComparison.OrdinalIgnoreCase) && s.TryGetValue(d.Key, out var byName))
                return byName;
        return s.TryGetValue(OutputKeys.All, out var all) ? all : new OutputSnapshot();
    }
}
