using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ShowCaller.Core.Engine;
using ShowCaller.Core.Models;
using ShowCaller.Core.Util;

namespace ShowCaller.Outputs;

internal interface IOutput : IDisposable
{
    OutputConfig Config { get; }
    string Key { get; }
    string Status { get; }
    void Update(OutputSnapshot s, IReadOnlyDictionary<string, string> labels);
}

/// <summary>Janela sem bordas em ecrã inteiro num monitor (saída HDMI/DisplayPort/SDI via placa).</summary>
internal sealed class HdmiOutput : IOutput
{
    private readonly Window _win;
    private readonly DeptView _view = new();
    private readonly MonitorInfo? _monitor;

    public OutputConfig Config { get; }
    public string Key { get; }
    public string Status { get; private set; }

    public HdmiOutput(OutputConfig cfg, string key)
    {
        Config = cfg; Key = key;
        _monitor = Monitors.Find(cfg.Screen) ?? Monitors.All().FirstOrDefault(m => !m.Primary);
        _win = new Window
        {
            Title = "SHOWCALLER · " + (cfg.Department == OutputKeys.All ? "Geral" : cfg.Department),
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Topmost = true,
            Background = Brushes.Black,
            Content = new Viewbox { Child = _view, Stretch = Stretch.Uniform },
            Cursor = System.Windows.Input.Cursors.None,
        };
        if (_monitor is null)
        {
            Status = "sem ecrã";
            return;
        }
        // posição provisória em DIPs; a final é aplicada em píxeis reais (lida com DPI diferentes)
        _win.WindowStartupLocation = WindowStartupLocation.Manual;
        _win.Left = _monitor.X; _win.Top = _monitor.Y; _win.Width = 800; _win.Height = 450;
        _win.SourceInitialized += (_, _) => Place();
        _win.Loaded += (_, _) => Place();
        _win.Show();
        Status = _monitor.Label;
    }

    private void Place()
    {
        if (_monitor is null) return;
        var hwnd = new WindowInteropHelper(_win).Handle;
        Monitors.SetWindowPos(hwnd, Monitors.HWND_TOPMOST, _monitor.X, _monitor.Y, _monitor.Width, _monitor.Height,
            Monitors.SWP_SHOWWINDOW | Monitors.SWP_NOACTIVATE);
    }

    public void Update(OutputSnapshot s, IReadOnlyDictionary<string, string> labels)
    {
        if (_monitor is null) return;
        _view.Render(s, labels);
    }

    public void Dispose()
    {
        try { _win.Close(); } catch { }
    }
}

/// <summary>Saída NDI: desenha a vista fora do ecrã e envia-a como fonte NDI.</summary>
internal sealed class NdiOutput : IOutput
{
    private readonly DeptView _view = new();
    private readonly Border _root;
    private readonly RenderTargetBitmap _rtb;
    private readonly byte[] _pixels;
    private readonly NdiSender _sender;
    private readonly int _w, _h;
    private long _lastSeq = -1;
    private string _lastSig = "";
    private DateTime _lastRender = DateTime.MinValue;
    private bool _flashPending;

    public OutputConfig Config { get; }
    public string Key { get; }
    public string Status { get; private set; }

    public NdiOutput(OutputConfig cfg, string key, string name, int w, int h, int fps)
    {
        Config = cfg; Key = key; _w = w; _h = h;
        _root = new Border
        {
            Background = Brushes.Black,
            Width = w, Height = h,
            Child = new Viewbox { Child = _view, Stretch = Stretch.Uniform },
        };
        _rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        _pixels = new byte[w * h * 4];
        _sender = new NdiSender(name, w, h, fps);
        Status = _sender.Start() ? "NDI · " + name : "NDI indisponível (" + _sender.Error + ")";
    }

    public void Update(OutputSnapshot s, IReadOnlyDictionary<string, string> labels)
    {
        // Redesenhar 1080p em software é caro: só quando muda algo visível,
        // no máximo ~2 vezes por segundo, exceto num GO (imediato).
        var now = DateTime.UtcNow;
        bool go = s.GoSequence != _lastSeq;
        var sig = JsonSerializer.Serialize(s with { Progress = Math.Round(s.Progress, 2) });
        bool changed = sig != _lastSig;
        if (!go && !_flashPending && (!changed || (now - _lastRender).TotalMilliseconds < 450)) return;

        _flashPending = go; // redesenha outra vez a seguir ao GO para apagar o flash
        _lastSeq = s.GoSequence;
        _lastSig = sig;
        _lastRender = now;

        try
        {
            _view.Render(s, labels);
            _root.Measure(new Size(_w, _h));
            _root.Arrange(new Rect(0, 0, _w, _h));
            _root.UpdateLayout();
            _rtb.Clear();
            _rtb.Render(_root);
            _rtb.CopyPixels(_pixels, _w * 4, 0);
            _sender.Submit(_pixels);
        }
        catch (Exception ex)
        {
            Status = "NDI erro: " + ex.Message;
        }
    }

    public void Dispose() => _sender.Dispose();
}

/// <summary>Cria/remove as saídas a partir das definições e alimenta-as com os snapshots.</summary>
internal sealed class OutputManager : IDisposable
{
    private readonly SnapshotHub _hub;
    private readonly Dispatcher _dispatcher;
    private readonly List<IOutput> _outputs = new();

    public OutputManager(SnapshotHub hub, Dispatcher dispatcher)
    {
        _hub = hub;
        _dispatcher = dispatcher;
        _hub.Published += OnPublished;
    }

    public bool On { get; private set; }
    public int Count => _outputs.Count;
    public IEnumerable<string> Statuses => _outputs.Select(o => o.Status);

    public static string DefaultNdiName(string dept) =>
        "SHOWCALLER - " + (dept == OutputKeys.All ? (Loc.English ? "All" : "Geral") : dept);

    /// <summary>(Re)cria todas as saídas. Chamar na thread da UI.</summary>
    public void Apply(AppSettings settings, Show show)
    {
        Clear();
        On = settings.OutputsOn;
        if (!On) return;
        foreach (var cfg in settings.Outputs.Where(o => o.Enabled))
        {
            try
            {
                string key = cfg.Department == OutputKeys.All ? OutputKeys.All
                    : show.FindDepartment(cfg.Department)?.Id ?? OutputKeys.All;
                IOutput o = cfg.Kind == OutputKind.Hdmi
                    ? new HdmiOutput(cfg, key)
                    : new NdiOutput(cfg, key, string.IsNullOrWhiteSpace(cfg.NdiName) ? DefaultNdiName(cfg.Department) : cfg.NdiName,
                        Math.Clamp(settings.NdiWidth, 320, 3840), Math.Clamp(settings.NdiHeight, 180, 2160), settings.NdiFps);
                _outputs.Add(o);
            }
            catch (Exception ex)
            {
                App.Log("OUTPUT", ex);
            }
        }
        OnPublished();
    }

    private void OnPublished()
    {
        if (!_dispatcher.CheckAccess()) { _dispatcher.BeginInvoke(new Action(OnPublished)); return; }
        var labels = _hub.Labels;
        foreach (var o in _outputs)
        {
            try { o.Update(_hub.Get(o.Key), labels); }
            catch (Exception ex) { App.Log("OUTPUT-UPDATE", ex); }
        }
    }

    public void Clear()
    {
        foreach (var o in _outputs) { try { o.Dispose(); } catch { } }
        _outputs.Clear();
    }

    public void Dispose()
    {
        _hub.Published -= OnPublished;
        Clear();
    }

    /// <summary>Desenha a vista de um departamento para um PNG (pré-visualização e testes automáticos).</summary>
    public static void RenderToPng(OutputSnapshot s, IReadOnlyDictionary<string, string> labels, string path, int w = 1920, int h = 1080)
    {
        var view = new DeptView();
        var root = new Border { Background = Brushes.Black, Width = w, Height = h, Child = new Viewbox { Child = view, Stretch = Stretch.Uniform } };
        view.Render(s, labels);
        root.Measure(new Size(w, h));
        root.Arrange(new Rect(0, 0, w, h));
        root.UpdateLayout();
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = System.IO.File.Create(path);
        enc.Save(fs);
    }

    /// <summary>Mostra o número/nome de cada ecrã durante uns segundos.</summary>
    public static void IdentifyScreens()
    {
        var wins = new List<Window>();
        int i = 1;
        foreach (var m in Monitors.All())
        {
            var w = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true,
                Background = new SolidColorBrush(Color.FromRgb(0x14, 0x18, 0x1E)), ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = m.X, Top = m.Y, Width = 400, Height = 300,
                Content = new Viewbox
                {
                    Margin = new Thickness(40),
                    Child = new TextBlock
                    {
                        Text = $"{i}\n{m.Label}", TextAlignment = TextAlignment.Center,
                        Foreground = Brushes.White, FontWeight = FontWeights.Black,
                    },
                },
            };
            var mon = m;
            w.SourceInitialized += (_, _) =>
            {
                var hwnd = new WindowInteropHelper(w).Handle;
                Monitors.SetWindowPos(hwnd, Monitors.HWND_TOPMOST, mon.X + mon.Width / 4, mon.Y + mon.Height / 4, mon.Width / 2, mon.Height / 2,
                    Monitors.SWP_SHOWWINDOW | Monitors.SWP_NOACTIVATE);
            };
            w.Show();
            wins.Add(w);
            i++;
        }
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        t.Tick += (_, _) => { t.Stop(); foreach (var w in wins) w.Close(); };
        t.Start();
    }
}
