using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ShowCaller.Core.Control;

public sealed record OscMessage(string Address, IReadOnlyList<object> Args);

/// <summary>Parser OSC 1.0 mínimo (int, float, string, bool, bundles).</summary>
public static class OscParser
{
    public static List<OscMessage> Parse(ReadOnlySpan<byte> data)
    {
        var list = new List<OscMessage>();
        try { ParseInto(data, list, 0); } catch { /* pacote inválido: ignora */ }
        return list;
    }

    private static void ParseInto(ReadOnlySpan<byte> data, List<OscMessage> list, int depth)
    {
        if (depth > 8 || data.Length < 4) return;
        if (data.Length >= 8 && data[..8].SequenceEqual("#bundle\0"u8))
        {
            int pos = 16; // "#bundle\0" + timetag
            while (pos + 4 <= data.Length)
            {
                int size = BinaryPrimitives.ReadInt32BigEndian(data.Slice(pos, 4));
                pos += 4;
                if (size <= 0 || pos + size > data.Length) break;
                ParseInto(data.Slice(pos, size), list, depth + 1);
                pos += size;
            }
            return;
        }

        int p = 0;
        var address = ReadString(data, ref p);
        if (!address.StartsWith('/')) return;
        var args = new List<object>();
        if (p < data.Length && data[p] == (byte)',')
        {
            var tags = ReadString(data, ref p);
            foreach (var t in tags.AsSpan(1))
            {
                switch (t)
                {
                    case 'i': args.Add(BinaryPrimitives.ReadInt32BigEndian(data.Slice(p, 4))); p += 4; break;
                    case 'f': args.Add(BinaryPrimitives.ReadSingleBigEndian(data.Slice(p, 4))); p += 4; break;
                    case 'd': args.Add(BinaryPrimitives.ReadDoubleBigEndian(data.Slice(p, 8))); p += 8; break;
                    case 'h': args.Add(BinaryPrimitives.ReadInt64BigEndian(data.Slice(p, 8))); p += 8; break;
                    case 's': case 'S': args.Add(ReadString(data, ref p)); break;
                    case 'T': args.Add(true); break;
                    case 'F': args.Add(false); break;
                    case 'N': case 'I': break;
                    case 'b':
                        int len = BinaryPrimitives.ReadInt32BigEndian(data.Slice(p, 4));
                        p += 4 + ((len + 3) & ~3);
                        break;
                    default: return; // tipo desconhecido: não arrisca
                }
            }
        }
        list.Add(new OscMessage(address, args));
    }

    private static string ReadString(ReadOnlySpan<byte> data, ref int p)
    {
        int start = p;
        while (p < data.Length && data[p] != 0) p++;
        var s = Encoding.UTF8.GetString(data[start..p]);
        p++; // terminador
        p = (p + 3) & ~3;
        return s;
    }

    /// <summary>Codifica uma mensagem OSC simples (usado nos testes e para feedback).</summary>
    public static byte[] Encode(string address, params object[] args)
    {
        var ms = new MemoryStream();
        void WriteStr(string s)
        {
            var b = Encoding.UTF8.GetBytes(s);
            ms.Write(b);
            int pad = 4 - (b.Length % 4);
            ms.Write(new byte[pad]);
        }
        WriteStr(address);
        var tags = new StringBuilder(",");
        foreach (var a in args) tags.Append(a switch { int => 'i', float => 'f', string => 's', bool b => b ? 'T' : 'F', _ => 's' });
        WriteStr(tags.ToString());
        Span<byte> buf = stackalloc byte[4];
        foreach (var a in args)
        {
            switch (a)
            {
                case int i: BinaryPrimitives.WriteInt32BigEndian(buf, i); ms.Write(buf); break;
                case float f: BinaryPrimitives.WriteSingleBigEndian(buf, f); ms.Write(buf); break;
                case bool: break;
                default: WriteStr(Convert.ToString(a, CultureInfo.InvariantCulture) ?? ""); break;
            }
        }
        return ms.ToArray();
    }
}

public enum RemoteCommand { Go, Back, GoTo, Reset, RestartTimer }

public sealed record RemoteAction(RemoteCommand Command, string? Argument = null, string Source = "");

/// <summary>
/// Converte endereços OSC em comandos:
///   /showcaller/go, /showcaller/back, /showcaller/goto 17, /showcaller/reset, /showcaller/restart
/// Também aceita /go, /back, /goto. Mensagens com argumento 0 (soltar botão) são ignoradas.
/// </summary>
public static class OscCommands
{
    public static RemoteAction? Map(OscMessage m)
    {
        var addr = m.Address.ToLowerInvariant().TrimEnd('/');
        if (addr.StartsWith("/showcaller")) addr = addr["/showcaller".Length..];
        if (addr.Length == 0) return null;

        object? first = m.Args.Count > 0 ? m.Args[0] : null;
        bool pressed = first switch
        {
            null => true,
            int i => i != 0,
            float f => f > 0.5f,
            double d => d > 0.5,
            long l => l != 0,
            bool b => b,
            _ => true,
        };

        switch (addr)
        {
            case "/go": return pressed ? new RemoteAction(RemoteCommand.Go, Source: "OSC") : null;
            case "/back": return pressed ? new RemoteAction(RemoteCommand.Back, Source: "OSC") : null;
            case "/reset": return pressed ? new RemoteAction(RemoteCommand.Reset, Source: "OSC") : null;
            case "/restart": return pressed ? new RemoteAction(RemoteCommand.RestartTimer, Source: "OSC") : null;
            case "/goto":
                if (first is null) return null;
                var arg = first switch
                {
                    float f => f.ToString("0.###", CultureInfo.InvariantCulture),
                    double d => d.ToString("0.###", CultureInfo.InvariantCulture),
                    _ => Convert.ToString(first, CultureInfo.InvariantCulture),
                };
                return new RemoteAction(RemoteCommand.GoTo, arg, "OSC");
        }
        // /showcaller/goto/17
        if (addr.StartsWith("/goto/") && pressed)
            return new RemoteAction(RemoteCommand.GoTo, addr["/goto/".Length..], "OSC");
        return null;
    }
}

/// <summary>Recetor OSC por UDP. Nunca deixa uma exceção derrubar a app.</summary>
public sealed class OscServer : IDisposable
{
    private UdpClient? _udp;
    private CancellationTokenSource? _cts;

    public event Action<RemoteAction>? Command;
    public event Action<OscMessage>? MessageReceived;
    public int Port { get; private set; }
    public bool IsRunning => _udp is not null;
    public string? LastError { get; private set; }

    public bool Start(int port, IPAddress? bind = null)
    {
        Stop();
        try
        {
            _udp = new UdpClient(new IPEndPoint(bind ?? IPAddress.Any, port));
            Port = port;
            LastError = null;
            _cts = new CancellationTokenSource();
            _ = Loop(_udp, _cts.Token);
            return true;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            _udp = null;
            return false;
        }
    }

    private async Task Loop(UdpClient udp, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var res = await udp.ReceiveAsync(ct).ConfigureAwait(false);
                foreach (var m in OscParser.Parse(res.Buffer))
                {
                    MessageReceived?.Invoke(m);
                    if (OscCommands.Map(m) is { } a) Command?.Invoke(a);
                }
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { /* ex.: ICMP port unreachable no Windows — continua */ }
            catch (Exception ex) { LastError = ex.Message; }
        }
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        try { _udp?.Dispose(); } catch { }
        _udp = null; _cts = null;
    }

    public void Dispose() => Stop();
}
