using System.Collections.Specialized;
using System.ComponentModel;

namespace ShowCaller.Core.Models;

/// <summary>Avisa quando o evento é alterado pelo utilizador (ignora o estado calculado pelo motor).</summary>
public sealed class ChangeTracker : IDisposable
{
    private static readonly HashSet<string> Computed = new()
    {
        nameof(Cue.State), nameof(Cue.ProjectedText), nameof(Cue.DeltaText), nameof(Cue.DeltaSign),
    };

    private readonly Show _show;
    public event Action? Changed;

    public ChangeTracker(Show show)
    {
        _show = show;
        show.PropertyChanged += OnProp;
        show.Cues.CollectionChanged += OnCues;
        show.Departments.CollectionChanged += OnDepts;
        foreach (var c in show.Cues) Attach(c);
        foreach (var d in show.Departments) d.PropertyChanged += OnProp;
    }

    private void Attach(Cue c)
    {
        c.PropertyChanged += OnCueProp;
        c.Values.PropertyChanged += OnProp;
    }

    private void Detach(Cue c)
    {
        c.PropertyChanged -= OnCueProp;
        c.Values.PropertyChanged -= OnProp;
    }

    private void OnCueProp(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is { } n && Computed.Contains(n)) return;
        Changed?.Invoke();
    }

    private void OnProp(object? s, PropertyChangedEventArgs e) => Changed?.Invoke();

    private void OnCues(object? s, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null) foreach (Cue c in e.OldItems) Detach(c);
        if (e.NewItems != null) foreach (Cue c in e.NewItems) Attach(c);
        if (e.Action == NotifyCollectionChangedAction.Reset)
            foreach (var c in _show.Cues) { Detach(c); Attach(c); }
        Changed?.Invoke();
    }

    private void OnDepts(object? s, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null) foreach (Department d in e.OldItems) d.PropertyChanged -= OnProp;
        if (e.NewItems != null) foreach (Department d in e.NewItems) d.PropertyChanged += OnProp;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _show.PropertyChanged -= OnProp;
        _show.Cues.CollectionChanged -= OnCues;
        _show.Departments.CollectionChanged -= OnDepts;
        foreach (var c in _show.Cues) Detach(c);
        foreach (var d in _show.Departments) d.PropertyChanged -= OnProp;
    }
}
