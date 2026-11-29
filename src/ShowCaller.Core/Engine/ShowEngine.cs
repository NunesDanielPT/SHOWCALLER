using ShowCaller.Core.Models;
using ShowCaller.Core.Util;

namespace ShowCaller.Core.Engine;

/// <summary>
/// Motor do espetáculo: sabe qual é a cue no ar, calcula tempos, atrasos e projeções,
/// e publica snapshots para as saídas. Todos os métodos devem ser chamados na thread da UI
/// (os pedidos de OSC/MIDI/web são reencaminhados para lá).
/// </summary>
public sealed class ShowEngine
{
    private Show _show;
    private string? _liveCueId;
    private int _lastLiveIndex = -1;
    private bool _ended;
    private DateTime? _liveStartedAt;
    private readonly Dictionary<string, DateTime> _actualStarts = new();
    private long _goSeq;

    public ShowEngine(Show show) => _show = show;

    public Func<DateTime> Clock { get; set; } = () => DateTime.Now;
    public SnapshotHub Hub { get; } = new();

    /// <summary>Segundos antes do fim da cue em que as saídas mostram STANDBY.</summary>
    public int StandbySeconds { get; set; } = 30;
    /// <summary>Quantas cues mostrar depois da próxima.</summary>
    public int UpcomingCount { get; set; } = 3;

    /// <summary>Disparado quando muda a cue no ar (GO, BACK, GOTO, reset).</summary>
    public event Action? CueChanged;

    public Show Show
    {
        get => _show;
        set { _show = value; Reset(); }
    }

    public bool Ended => _ended;
    public DateTime? LiveStartedAt => _liveStartedAt;

    public int LiveIndex
    {
        get
        {
            if (_ended) return _show.Cues.Count;
            if (_liveCueId is null) return -1;
            for (int i = 0; i < _show.Cues.Count; i++)
                if (_show.Cues[i].Id == _liveCueId) { _lastLiveIndex = i; return i; }
            // a cue no ar foi apagada: mantém a posição
            _liveCueId = null;
            if (_show.Cues.Count == 0) { _lastLiveIndex = -1; return -1; }
            var idx = Math.Clamp(_lastLiveIndex, 0, _show.Cues.Count - 1);
            _liveCueId = _show.Cues[idx].Id;
            return idx;
        }
    }

    public Cue? LiveCue { get { var i = LiveIndex; return i >= 0 && i < _show.Cues.Count ? _show.Cues[i] : null; } }
    public Cue? NextCue { get { var i = LiveIndex + 1; return i >= 0 && i < _show.Cues.Count ? _show.Cues[i] : null; } }

    // ---------------- Comandos ----------------

    public void Go()
    {
        if (_ended || _show.Cues.Count == 0) return;
        var next = LiveIndex + 1;
        if (next >= _show.Cues.Count) { _ended = true; _liveCueId = null; _liveStartedAt = null; }
        else SetLive(next);
        Changed();
    }

    public void Back()
    {
        if (_show.Cues.Count == 0) return;
        int target = (_ended ? _show.Cues.Count : LiveIndex) - 1;
        _ended = false;
        if (target < 0) { _liveCueId = null; _liveStartedAt = null; _lastLiveIndex = -1; }
        else SetLive(target);
        Changed();
    }

    public void GoTo(int index)
    {
        if (index < 0 || index >= _show.Cues.Count) return;
        _ended = false;
        SetLive(index);
        Changed();
    }

    /// <summary>Vai para a cue com este número ("17") — usado por OSC.</summary>
    public bool GoToNumber(string number)
    {
        number = number.Trim();
        for (int i = 0; i < _show.Cues.Count; i++)
            if (string.Equals(_show.Cues[i].Number, number, StringComparison.OrdinalIgnoreCase)) { GoTo(i); return true; }
        // "17.0" vindo de um float OSC
        if (double.TryParse(number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d))
            for (int i = 0; i < _show.Cues.Count; i++)
                if (double.TryParse(_show.Cues[i].Number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var c) && Math.Abs(c - d) < 1e-6)
                { GoTo(i); return true; }
        return false;
    }

    /// <summary>Reinicia o tempo da cue no ar sem mudar de cue.</summary>
    public void RestartLiveTimer()
    {
        if (LiveCue is null) return;
        _liveStartedAt = Clock();
        Changed();
    }

    public void Reset()
    {
        _liveCueId = null; _lastLiveIndex = -1; _ended = false; _liveStartedAt = null;
        _actualStarts.Clear();
        Changed();
    }

    private void SetLive(int index)
    {
        var cue = _show.Cues[index];
        _liveCueId = cue.Id;
        _lastLiveIndex = index;
        _liveStartedAt = Clock();
        _actualStarts[cue.Id] = _liveStartedAt.Value;
    }

    private void Changed()
    {
        _goSeq++;
        Update();
        CueChanged?.Invoke();
    }

    // ---------------- Tempo ----------------

    /// <summary>Chamar regularmente (ex.: 4x por segundo).</summary>
    public void Tick()
    {
        var live = LiveCue;
        if (live is { AutoFollow: true } && _liveStartedAt is { } st && live.Duration > TimeSpan.Zero
            && Clock() - st >= live.Duration)
        {
            Go();
            return;
        }
        Update();
    }

    public TimeSpan Elapsed => _liveStartedAt is { } st ? Clock() - st : TimeSpan.Zero;
    public TimeSpan Remaining => LiveCue is { } c && _liveStartedAt is { } st ? st + c.Duration - Clock() : TimeSpan.Zero;

    private DateTime BaseDate => (_liveStartedAt ?? Clock()).Date;

    private DateTime? Planned(Cue c) => c.PlannedStart is { } t ? BaseDate + t : null;

    /// <summary>Recalcula estados e projeções de todas as cues e publica os snapshots.</summary>
    public void Update()
    {
        var now = Clock();
        var cues = _show.Cues;
        int liveIdx = LiveIndex;

        // hora prevista real de cada cue
        var projected = new DateTime?[cues.Count];
        DateTime cursor;
        if (_ended) cursor = now;
        else if (liveIdx >= 0 && _liveStartedAt is { } st)
        {
            var liveEnd = st + cues[liveIdx].Duration;
            projected[liveIdx] = st;
            cursor = liveEnd > now ? liveEnd : now;
        }
        else
        {
            cursor = now;
            if (cues.Count > 0 && Planned(cues[0]) is { } p0 && p0 > now) cursor = p0;
        }
        for (int i = Math.Max(0, liveIdx + 1); i < cues.Count && !_ended; i++)
        {
            projected[i] = cursor;
            cursor += cues[i].Duration;
        }

        for (int i = 0; i < cues.Count; i++)
        {
            var c = cues[i];
            c.State = _ended || i < liveIdx ? CueState.Done
                : i == liveIdx ? CueState.Live
                : i == liveIdx + 1 ? CueState.Next
                : CueState.Upcoming;

            DateTime? when = c.State == CueState.Done
                ? (_actualStarts.TryGetValue(c.Id, out var a) ? a : null)
                : projected[i];
            c.ProjectedText = when is { } w ? w.ToString("HH:mm") : "";

            if (when is { } w2 && Planned(c) is { } pl)
            {
                var delta = w2 - pl;
                c.DeltaText = TimeFormat.Delta(delta);
                c.DeltaSign = Math.Abs(delta.TotalSeconds) < 30 ? 0 : Math.Sign(delta.TotalSeconds);
            }
            else { c.DeltaText = ""; c.DeltaSign = 0; }
        }

        Publish(now, liveIdx, projected);
    }

    private void Publish(DateTime now, int liveIdx, DateTime?[] projected)
    {
        var cues = _show.Cues;
        var live = liveIdx >= 0 && liveIdx < cues.Count ? cues[liveIdx] : null;
        var next = liveIdx + 1 >= 0 && liveIdx + 1 < cues.Count && !_ended ? cues[liveIdx + 1] : null;

        // atraso geral: primeira cue a seguir com hora prevista
        string delayText = ""; int delaySign = 0;
        for (int i = Math.Max(0, liveIdx); i < cues.Count && !_ended; i++)
        {
            if (cues[i].DeltaText.Length > 0) { delayText = cues[i].DeltaText; delaySign = cues[i].DeltaSign; break; }
        }

        var remaining = Remaining;
        var dur = live?.Duration ?? TimeSpan.Zero;
        double progress = live is null || dur <= TimeSpan.Zero ? 0 : Math.Clamp(Elapsed.TotalSeconds / dur.TotalSeconds, 0, 1);
        bool overrun = live is not null && dur > TimeSpan.Zero && remaining < TimeSpan.Zero;
        bool standby = live is not null && next is not null && dur > TimeSpan.Zero
                       && remaining.TotalSeconds <= StandbySeconds;

        var depts = _show.Departments.ToList();
        var refs = new List<DeptRef> { new(OutputKeys.All, "", "#FFFFFF") };
        refs.AddRange(depts.Select(d => new DeptRef(d.Id, d.Name, d.Color)));

        var upcomingIdx = Enumerable.Range(liveIdx + 2, Math.Max(0, UpcomingCount))
            .Where(i => i >= 0 && i < cues.Count && !_ended).ToList();

        var result = new Dictionary<string, OutputSnapshot>();
        foreach (var r in refs)
        {
            Department? dept = r.Key == OutputKeys.All ? null : depts.First(d => d.Id == r.Key);
            result[r.Key] = new OutputSnapshot
            {
                Key = r.Key,
                DeptName = dept?.Name ?? "",
                DeptColor = dept?.Color ?? "#FFFFFF",
                ShowName = _show.Name,
                Clock = now.ToString("HH:mm:ss"),
                Running = live is not null,
                Ended = _ended,
                Live = live is null ? null : Info(live, dept, depts),
                Next = next is null ? null : Info(next, dept, depts),
                Upcoming = upcomingIdx.Select(i => Info(cues[i], dept, depts)).ToList(),
                Elapsed = live is null ? "" : TimeFormat.Duration(Elapsed),
                Remaining = live is null ? "" : TimeFormat.Countdown(remaining),
                Progress = progress,
                Overrun = overrun,
                Standby = standby,
                ShowDelay = delayText,
                ShowDelaySign = delaySign,
                GoSequence = _goSeq,
            };
        }
        Hub.Publish(result, refs);
    }

    private static CueInfo Info(Cue c, Department? dept, List<Department> all)
    {
        var lines = dept is null
            ? all.Select(d => new DeptLine(d.Name, d.Color, c.Values[d.Id])).ToList()
            : new List<DeptLine>();
        return new CueInfo(
            c.Number, c.Title, c.Speaker, c.Notes,
            c.PlannedStartText, c.ProjectedText, c.DeltaText, c.DeltaSign,
            TimeFormat.Duration(c.Duration),
            dept is null ? "" : c.Values[dept.Id],
            lines,
            c.Script);
    }
}
