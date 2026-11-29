using System.Runtime.InteropServices;

namespace ShowCaller.Control;

/// <summary>Entrada MIDI via winmm (sem dependências). Os eventos chegam numa thread do driver.</summary>
internal sealed class MidiInput : IDisposable
{
    private IntPtr _handle;
    private MidiInProc? _proc; // referência mantida para o GC não recolher o callback

    public string DeviceName { get; private set; } = "";
    public bool IsOpen => _handle != IntPtr.Zero;

    /// <summary>(status, data1, data2)</summary>
    public event Action<int, int, int>? Message;

    public static List<string> Devices()
    {
        var list = new List<string>();
        try
        {
            int n = midiInGetNumDevs();
            for (int i = 0; i < n; i++)
            {
                var caps = new MIDIINCAPS();
                if (midiInGetDevCaps((IntPtr)i, ref caps, Marshal.SizeOf<MIDIINCAPS>()) == 0)
                    list.Add(caps.szPname ?? $"MIDI {i}");
            }
        }
        catch { }
        return list;
    }

    public bool Open(string name)
    {
        Close();
        if (string.IsNullOrWhiteSpace(name)) return false;
        var devs = Devices();
        int id = devs.FindIndex(d => string.Equals(d, name, StringComparison.OrdinalIgnoreCase));
        if (id < 0) return false;
        try
        {
            _proc = Callback;
            if (midiInOpen(out _handle, id, _proc, IntPtr.Zero, CALLBACK_FUNCTION) != 0) { _handle = IntPtr.Zero; return false; }
            midiInStart(_handle);
            DeviceName = name;
            return true;
        }
        catch { _handle = IntPtr.Zero; return false; }
    }

    private void Callback(IntPtr h, int msg, IntPtr instance, IntPtr p1, IntPtr p2)
    {
        if (msg != MIM_DATA) return;
        try
        {
            long v = p1.ToInt64();
            int status = (int)(v & 0xFF), d1 = (int)((v >> 8) & 0xFF), d2 = (int)((v >> 16) & 0xFF);
            if (status < 0x80 || status >= 0xF0) return; // ignora clock/sysex
            Message?.Invoke(status, d1, d2);
        }
        catch { }
    }

    public void Close()
    {
        if (_handle == IntPtr.Zero) return;
        try { midiInStop(_handle); midiInReset(_handle); midiInClose(_handle); } catch { }
        _handle = IntPtr.Zero;
        DeviceName = "";
    }

    public void Dispose() => Close();

    private const int CALLBACK_FUNCTION = 0x30000;
    private const int MIM_DATA = 0x3C3;

    private delegate void MidiInProc(IntPtr hMidiIn, int wMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MIDIINCAPS
    {
        public ushort wMid;
        public ushort wPid;
        public uint vDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname;
        public uint dwSupport;
    }

    [DllImport("winmm.dll")] private static extern int midiInGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "midiInGetDevCapsW")]
    private static extern int midiInGetDevCaps(IntPtr deviceId, ref MIDIINCAPS caps, int size);
    [DllImport("winmm.dll")] private static extern int midiInOpen(out IntPtr handle, int deviceId, MidiInProc proc, IntPtr instance, int flags);
    [DllImport("winmm.dll")] private static extern int midiInStart(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int midiInStop(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int midiInReset(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int midiInClose(IntPtr handle);
}
