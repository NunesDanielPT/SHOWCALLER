using System.Windows.Input;

namespace ShowCaller.Control;

/// <summary>Atalhos de teclado configuráveis no formato "Ctrl+Shift+G", "Space", "F11".</summary>
internal static class Shortcuts
{
    public static string Format(Key key, ModifierKeys mods)
    {
        var parts = new List<string>();
        if (mods.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (mods.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (mods.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    public static bool TryParse(string? text, out Key key, out ModifierKeys mods)
    {
        key = Key.None; mods = ModifierKeys.None;
        if (string.IsNullOrWhiteSpace(text)) return false;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= ModifierKeys.Control; break;
                case "shift": mods |= ModifierKeys.Shift; break;
                case "alt": mods |= ModifierKeys.Alt; break;
                default:
                    if (!Enum.TryParse(raw, true, out key)) return false;
                    break;
            }
        }
        return key != Key.None;
    }

    public static bool Matches(string? gesture, Key key, ModifierKeys mods)
        => TryParse(gesture, out var k, out var m) && k == key && m == mods;

    /// <summary>Nome legível para mostrar no ecrã.</summary>
    public static string Display(string? gesture)
    {
        if (!TryParse(gesture, out var k, out var m)) return "—";
        var name = k switch
        {
            Key.Space => "Espaço/Space",
            Key.Back => "Backspace",
            Key.Return => "Enter",
            Key.Escape => "Esc",
            Key.PageDown => "Page Down",
            Key.PageUp => "Page Up",
            _ => k.ToString(),
        };
        return Format(Key.None, m).Replace("None", "") + name;
    }

    /// <summary>Tecla real (resolve Alt+tecla e teclas de sistema).</summary>
    public static Key RealKey(KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        _ => e.Key,
    };

    public static bool IsModifierOnly(Key k) => k is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
        or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;
}
