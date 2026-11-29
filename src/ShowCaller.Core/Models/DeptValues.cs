using System.ComponentModel;

namespace ShowCaller.Core.Models;

/// <summary>
/// Indicações de cada departamento para uma cue. Indexador seguro (chave em falta devolve ""),
/// para que o WPF possa fazer binding a "Values[idDoDepartamento]".
/// </summary>
public sealed class DeptValues : INotifyPropertyChanged
{
    private readonly Dictionary<string, string> _data;

    public DeptValues() => _data = new Dictionary<string, string>();
    public DeptValues(IDictionary<string, string>? data)
        => _data = data is null ? new() : new Dictionary<string, string>(data);

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key]
    {
        get => key is not null && _data.TryGetValue(key, out var v) ? v : "";
        set
        {
            if (key is null) return;
            value ??= "";
            if (_data.TryGetValue(key, out var old) && old == value) return;
            if (value.Length == 0) _data.Remove(key); else _data[key] = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        }
    }

    public Dictionary<string, string> Data => _data;

    public void Remove(string key)
    {
        if (_data.Remove(key))
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }

    public DeptValues Clone() => new(_data);
}
