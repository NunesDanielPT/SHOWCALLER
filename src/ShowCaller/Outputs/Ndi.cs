using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ShowCaller.Outputs;

/// <summary>
/// Ligação mínima ao NDI Runtime (Processing.NDI.Lib.x64.dll), carregado dinamicamente.
/// Se o runtime não estiver instalado, a app continua a funcionar sem NDI.
/// </summary>
internal static class Ndi
{
    private const string Lib = "Processing.NDI.Lib.x64.dll";
    private static bool? _available;
    private static readonly object Gate = new();

    static Ndi()
    {
        try { NativeLibrary.SetDllImportResolver(typeof(Ndi).Assembly, Resolve); } catch { }
    }

    private static IntPtr Resolve(string name, Assembly asm, DllImportSearchPath? path)
    {
        if (!name.Equals(Lib, StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;
        var dirs = new List<string>();
        foreach (var v in new[] { "NDI_RUNTIME_DIR_V6", "NDI_RUNTIME_DIR_V5", "NDI_RUNTIME_DIR_V4" })
            if (Environment.GetEnvironmentVariable(v) is { Length: > 0 } d) dirs.Add(d);
        dirs.Add(AppContext.BaseDirectory);
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        dirs.Add(Path.Combine(pf, "NDI", "NDI 6 Runtime", "v6"));
        dirs.Add(Path.Combine(pf, "NDI", "NDI 5 Runtime", "v5"));
        dirs.Add(Path.Combine(pf, "NDI", "NDI 6 Tools", "Runtime"));
        foreach (var d in dirs)
        {
            var p = Path.Combine(d, Lib);
            if (File.Exists(p) && NativeLibrary.TryLoad(p, out var h)) return h;
        }
        return IntPtr.Zero;
    }

    /// <summary>Inicializa o NDI uma vez. Devolve false se o runtime não existir ou o CPU não for suportado.</summary>
    public static bool Available
    {
        get
        {
            lock (Gate)
            {
                if (_available is { } a) return a;
                try { _available = NDIlib_initialize(); }
                catch { _available = false; }
                return _available.Value;
            }
        }
    }

    public const int FourCC_BGRA = 'B' | ('G' << 8) | ('R' << 16) | ('A' << 24);
    public const int FrameFormatProgressive = 1;
    public const long TimecodeSynthesize = long.MaxValue;

    [StructLayout(LayoutKind.Sequential)]
    public struct SendCreate
    {
        public IntPtr p_ndi_name;
        public IntPtr p_groups;
        [MarshalAs(UnmanagedType.U1)] public bool clock_video;
        [MarshalAs(UnmanagedType.U1)] public bool clock_audio;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct VideoFrameV2
    {
        public int xres;
        public int yres;
        public int FourCC;
        public int frame_rate_N;
        public int frame_rate_D;
        public float picture_aspect_ratio;
        public int frame_format_type;
        public long timecode;
        public IntPtr p_data;
        public int line_stride_in_bytes;
        public IntPtr p_metadata;
        public long timestamp;
    }

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool NDIlib_initialize();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr NDIlib_send_create(ref SendCreate settings);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern void NDIlib_send_destroy(IntPtr instance);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    public static extern void NDIlib_send_send_video_v2(IntPtr instance, ref VideoFrameV2 frame);
}

/// <summary>
/// Uma fonte NDI. A UI escreve imagens novas com <see cref="Submit"/>; uma thread própria
/// envia a última imagem ao ritmo definido, para os recetores nunca ficarem sem sinal.
/// </summary>
internal sealed class NdiSender : IDisposable
{
    private IntPtr _instance;
    private IntPtr _front, _back;   // _front: a ser enviado · _back: escrito pela UI
    private bool _dirty;
    private readonly int _w, _h, _fps;
    private readonly object _lock = new();
    private Thread? _thread;
    private volatile bool _running;
    private bool _hasFrame;

    public string Name { get; }
    public string? Error { get; private set; }

    public NdiSender(string name, int width, int height, int fps)
    {
        Name = name; _w = width; _h = height; _fps = Math.Clamp(fps, 1, 60);
    }

    public bool Start()
    {
        if (!Ndi.Available) { Error = "NDI Runtime"; return false; }
        var namePtr = Marshal.StringToCoTaskMemUTF8(Name);
        try
        {
            var create = new Ndi.SendCreate { p_ndi_name = namePtr, p_groups = IntPtr.Zero, clock_video = true, clock_audio = false };
            _instance = Ndi.NDIlib_send_create(ref create);
        }
        catch (Exception ex) { Error = ex.Message; _instance = IntPtr.Zero; }
        finally { Marshal.FreeCoTaskMem(namePtr); }
        if (_instance == IntPtr.Zero) { Error ??= "NDIlib_send_create"; return false; }

        _front = Marshal.AllocHGlobal(_w * _h * 4);
        _back = Marshal.AllocHGlobal(_w * _h * 4);
        _running = true;
        _thread = new Thread(Loop) { IsBackground = true, Name = "NDI " + Name, Priority = ThreadPriority.AboveNormal };
        _thread.Start();
        return true;
    }

    /// <summary>Copia uma imagem BGRA (largura×altura×4) para envio.</summary>
    public void Submit(byte[] bgra)
    {
        if (bgra.Length < _w * _h * 4) return;
        lock (_lock)
        {
            if (_back == IntPtr.Zero) return;
            Marshal.Copy(bgra, 0, _back, _w * _h * 4);
            _dirty = true;
        }
    }

    private void Loop()
    {
        var frame = new Ndi.VideoFrameV2
        {
            xres = _w, yres = _h, FourCC = Ndi.FourCC_BGRA,
            frame_rate_N = _fps, frame_rate_D = 1,
            picture_aspect_ratio = (float)_w / _h,
            frame_format_type = Ndi.FrameFormatProgressive,
            timecode = Ndi.TimecodeSynthesize,
            line_stride_in_bytes = _w * 4,
            p_metadata = IntPtr.Zero,
        };
        while (_running)
        {
            try
            {
                lock (_lock)
                {
                    if (_dirty)
                    {
                        (_front, _back) = (_back, _front);
                        _dirty = false;
                        _hasFrame = true;
                    }
                }
                if (_hasFrame && _instance != IntPtr.Zero)
                {
                    frame.p_data = _front;
                    // com clock_video=true o NDI espera o tempo certo entre imagens (fora do lock)
                    Ndi.NDIlib_send_send_video_v2(_instance, ref frame);
                }
                else Thread.Sleep(50);
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                Thread.Sleep(500);
            }
        }
    }

    public void Dispose()
    {
        _running = false;
        try { _thread?.Join(1000); } catch { }
        lock (_lock)
        {
            if (_thread is { IsAlive: true }) return; // ainda a enviar: não liberta memória em uso
            if (_instance != IntPtr.Zero) { try { Ndi.NDIlib_send_destroy(_instance); } catch { } _instance = IntPtr.Zero; }
            if (_front != IntPtr.Zero) { Marshal.FreeHGlobal(_front); _front = IntPtr.Zero; }
            if (_back != IntPtr.Zero) { Marshal.FreeHGlobal(_back); _back = IntPtr.Zero; }
        }
    }
}
