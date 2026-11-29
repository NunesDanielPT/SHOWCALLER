using System.Globalization;
using System.Text.RegularExpressions;

namespace ShowCaller.Core.Util;

public static class TimeFormat
{
    /// <summary>"09:30"</summary>
    public static string ClockShort(TimeSpan t)
    {
        t = Normalize(t);
        return $"{(int)t.TotalHours:00}:{t.Minutes:00}";
    }

    /// <summary>"09:30:15"</summary>
    public static string Clock(TimeSpan t)
    {
        t = Normalize(t);
        return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
    }

    /// <summary>"05:00" ou "1:05:00"</summary>
    public static string Duration(TimeSpan d)
    {
        if (d < TimeSpan.Zero) d = d.Negate();
        var totalSec = (long)Math.Round(d.TotalSeconds);
        var h = totalSec / 3600; var m = (totalSec % 3600) / 60; var s = totalSec % 60;
        return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m:00}:{s:00}";
    }

    /// <summary>Contagem com sinal: "-00:12" quando passou do tempo.</summary>
    public static string Countdown(TimeSpan remaining)
        => (remaining < TimeSpan.Zero ? "-" : "") + Duration(remaining);

    /// <summary>"+04:10" (atraso) / "-01:00" (adiantado) / "±00:00".</summary>
    public static string Delta(TimeSpan delta)
    {
        var sec = (long)Math.Round(delta.TotalSeconds);
        if (Math.Abs(sec) < 1) return "±00:00";
        return (sec > 0 ? "+" : "-") + Duration(TimeSpan.FromSeconds(Math.Abs(sec)));
    }

    private static TimeSpan Normalize(TimeSpan t)
    {
        var ticks = t.Ticks % TimeSpan.TicksPerDay;
        if (ticks < 0) ticks += TimeSpan.TicksPerDay;
        return new TimeSpan(ticks);
    }
}

public static partial class TimeParse
{
    /// <summary>Hora do dia: "9:30", "09:30:00", "9h30", "9h", "930", "0930".</summary>
    public static bool TryClock(string? text, out TimeSpan time)
    {
        time = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim().ToLowerInvariant().Replace('.', ':').Replace(" ", "");

        var m = ClockRx().Match(s);
        if (m.Success)
        {
            int h = int.Parse(m.Groups[1].Value);
            int min = m.Groups[2].Success && m.Groups[2].Value.Length > 0 ? int.Parse(m.Groups[2].Value) : 0;
            int sec = m.Groups[3].Success && m.Groups[3].Value.Length > 0 ? int.Parse(m.Groups[3].Value) : 0;
            if (h > 23 || min > 59 || sec > 59) return false;
            time = new TimeSpan(h, min, sec);
            return true;
        }
        if (s.Length is 3 or 4 && s.All(char.IsDigit))
        {
            int v = int.Parse(s);
            int h = v / 100, min = v % 100;
            if (h > 23 || min > 59) return false;
            time = new TimeSpan(h, min, 0);
            return true;
        }
        // Formatos com AM/PM e outros que o .NET conheça
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.NoCurrentDateDefault, out var dt))
        {
            time = dt.TimeOfDay;
            return true;
        }
        return false;
    }

    /// <summary>Duração: "5" (min), "5:30" (mm:ss), "1:05:00", "90s", "10min", "1h30", "1h 30m".</summary>
    public static bool TryDuration(string? text, out TimeSpan duration)
    {
        duration = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim().ToLowerInvariant().Replace(',', '.').Replace(" ", "");

        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes))
        {
            if (minutes < 0) return false;
            duration = TimeSpan.FromSeconds(Math.Round(minutes * 60));
            return true;
        }

        var parts = s.Split(':');
        if (parts.Length is 2 or 3 && parts.All(p => p.Length > 0 && p.All(char.IsDigit)))
        {
            var n = parts.Select(int.Parse).ToArray();
            duration = parts.Length == 2
                ? new TimeSpan(0, n[0], n[1])
                : new TimeSpan(n[0], n[1], n[2]);
            return true;
        }

        var m = UnitsRx().Match(s);
        if (m.Success && m.Length == s.Length && s.Length > 0)
        {
            double h = m.Groups[1].Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
            double mi = m.Groups[2].Success ? double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
            double se = m.Groups[3].Success ? double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
            // "1h30" -> 30 sem unidade depois de horas = minutos
            if (m.Groups[4].Success) mi += double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
            if (h == 0 && mi == 0 && se == 0 && !m.Groups[4].Success) return false;
            duration = TimeSpan.FromSeconds(Math.Round(h * 3600 + mi * 60 + se));
            return true;
        }
        return false;
    }

    [GeneratedRegex(@"^(\d{1,2})(?:[:h](\d{0,2}))?(?::(\d{1,2}))?$")]
    private static partial Regex ClockRx();

    [GeneratedRegex(@"^(?:(\d+(?:\.\d+)?)h)?(?:(\d+(?:\.\d+)?)(?:m|min|mins|minutos|minutes))?(?:(\d+(?:\.\d+)?)(?:s|seg|sec|segundos|seconds))?(?:(?<=h)(\d+))?$")]
    private static partial Regex UnitsRx();
}
