using System.Net.Sockets;
using ShowCaller.Core.Engine;

namespace ShowCaller.Core.Control;

/// <summary>
/// Envia o estado do espetáculo para variáveis personalizadas do Bitfocus Companion,
/// usando a API OSC do próprio Companion (porta 12321): /custom-variable/&lt;nome&gt;/value &lt;texto&gt;.
/// Nos botões usa-se $(custom:sc_live_title), $(custom:sc_remaining), etc.
/// </summary>
public sealed class CompanionFeedback : IDisposable
{
    /// <summary>Nomes das variáveis (criar no Companion em Variables ▸ Custom Variables).</summary>
    public static readonly string[] VariableNames =
    {
        "sc_live_num", "sc_live_title", "sc_live_speaker", "sc_next_num", "sc_next_title",
        "sc_remaining", "sc_elapsed", "sc_delay", "sc_clock", "sc_standby", "sc_overrun",
    };

    private UdpClient? _udp;
    private string _host = "127.0.0.1";
    private int _port = 12321;
    private readonly Dictionary<string, string> _sent = new();
    private DateTime _lastFull = DateTime.MinValue;

    public bool IsRunning => _udp is not null;
    public string? LastError { get; private set; }

    public void Start(string host, int port)
    {
        Stop();
        try
        {
            _host = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            _port = port;
            _udp = new UdpClient();
            _sent.Clear();
            LastError = null;
        }
        catch (Exception ex) { LastError = ex.Message; _udp = null; }
    }

    public static Dictionary<string, string> Values(OutputSnapshot s) => new()
    {
        ["sc_live_num"] = s.Live?.Number ?? "",
        ["sc_live_title"] = s.Live?.Title ?? "",
        ["sc_live_speaker"] = s.Live?.Speaker ?? "",
        ["sc_next_num"] = s.Next?.Number ?? "",
        ["sc_next_title"] = s.Next?.Title ?? "",
        ["sc_remaining"] = s.Remaining,
        ["sc_elapsed"] = s.Elapsed,
        ["sc_delay"] = s.ShowDelay,
        ["sc_clock"] = s.Clock,
        ["sc_standby"] = s.Standby ? "1" : "0",
        ["sc_overrun"] = s.Overrun ? "1" : "0",
    };

    /// <summary>Envia só o que mudou (e tudo de 10 em 10 segundos, caso o Companion tenha reiniciado).</summary>
    public void Update(OutputSnapshot s)
    {
        var udp = _udp;
        if (udp is null) return;
        bool full = (DateTime.UtcNow - _lastFull).TotalSeconds >= 10;
        if (full) _lastFull = DateTime.UtcNow;
        foreach (var (name, value) in Values(s))
        {
            if (!full && _sent.TryGetValue(name, out var old) && old == value) continue;
            _sent[name] = value;
            try
            {
                var pkt = OscParser.Encode($"/custom-variable/{name}/value", value);
                udp.Send(pkt, pkt.Length, _host, _port);
            }
            catch (Exception ex) { LastError = ex.Message; }
        }
    }

    public void Stop()
    {
        try { _udp?.Dispose(); } catch { }
        _udp = null;
    }

    public void Dispose() => Stop();
}
