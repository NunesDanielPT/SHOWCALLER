using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ShowCaller.Core.Engine;

namespace ShowCaller.Outputs;

/// <summary>
/// Ecrã de um departamento (1920×1080): NO AR, PRÓXIMA, contagem, a seguir e atraso.
/// Usado nas janelas HDMI, nas saídas NDI e na pré-visualização.
/// </summary>
public partial class DeptView : UserControl
{
    private static readonly Brush LiveRed = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x3B, 0x3B)));
    private static readonly Brush NextAmber = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0x20)));
    private static readonly Brush OkGreen = Freeze(new SolidColorBrush(Color.FromRgb(0x3D, 0xDC, 0x84)));
    private static readonly Brush White = Freeze(new SolidColorBrush(Color.FromRgb(0xF2, 0xF4, 0xF7)));
    private static readonly Brush Dim = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x94, 0xA3)));
    private static readonly Brush CardLine = Freeze(new SolidColorBrush(Color.FromRgb(0x25, 0x2B, 0x34)));

    private long _lastSeq = -1;
    private DateTime _flashUntil;

    public DeptView() => InitializeComponent();

    private static Brush Freeze(SolidColorBrush b) { b.Freeze(); return b; }

    public static Brush BrushFrom(string hex, Brush fallback)
    {
        try
        {
            if (ColorConverter.ConvertFromString(hex) is Color c) return Freeze(new SolidColorBrush(c));
        }
        catch { }
        return fallback;
    }

    private static string L(IReadOnlyDictionary<string, string> labels, string key, string fallback)
        => labels.TryGetValue(key, out var v) && v.Length > 0 ? v : fallback;

    public void Render(OutputSnapshot s, IReadOnlyDictionary<string, string> labels)
    {
        bool isAll = s.Key == OutputKeys.All;
        var deptBrush = isAll ? White : BrushFrom(s.DeptColor, White);

        DeptBar.Background = deptBrush;
        LiveInstrBox.BorderBrush = deptBrush;
        NextInstrBox.BorderBrush = deptBrush;
        DeptName.Text = isAll ? L(labels, "general", "GERAL") : s.DeptName.ToUpperInvariant();
        ShowName.Text = s.ShowName;
        ClockText.Text = s.Clock;

        LivePill.Text = L(labels, "onAir", "NO AR");
        NextPill.Text = s.Standby ? L(labels, "standby", "STANDBY") : L(labels, "next", "PRÓXIMA");
        UpcomingLabel.Text = L(labels, "upcoming", "A SEGUIR");
        DelayLabel.Text = L(labels, "delay", "Atraso");

        // NO AR
        var live = s.Live;
        LiveNumber.Text = live?.Number is { Length: > 0 } n ? n : "—";
        LiveTitle.Text = live?.Title ?? (s.Ended ? L(labels, "ended", "FIM") : L(labels, "waiting", "A aguardar início"));
        LiveSpeaker.Text = live?.Speaker ?? "";
        FillInstruction(LiveInstrBox, LiveInstruction, LiveDepts, live, isAll, labels, 34, 44);

        RemainText.Text = s.Remaining;
        RemainText.Foreground = s.Overrun ? LiveRed : s.Standby ? NextAmber : White;
        ElapsedText.Text = live is null ? "" : $"{L(labels, "elapsed", "Decorrido")} {s.Elapsed}";
        DurationText.Text = live is null ? "" : $"{L(labels, "duration", "Duração")} {live.DurationText}";
        ProgressScale.ScaleX = s.Progress;
        ProgressFill.Background = s.Overrun ? LiveRed : OkGreen;

        // PRÓXIMA
        var next = s.Next;
        NextNumber.Text = next?.Number is { Length: > 0 } nn ? nn : "—";
        NextTitle.Text = next?.Title ?? (live is not null ? L(labels, "lastCue", "Última cue") : "");
        NextSpeaker.Text = next?.Speaker ?? "";
        FillInstruction(NextInstrBox, NextInstruction, NextDepts, next, isAll, labels, 26, 32);
        NextWhen.Text = next is null ? "" :
            $"{L(labels, "at", "Prevista às")} {next.ProjectedText}" +
            (next.PlannedText.Length > 0 ? $" · {L(labels, "planned", "alinhamento")} {next.PlannedText}" : "");
        NextCard.BorderBrush = s.Standby ? NextAmber : CardLine;

        // A SEGUIR
        UpcomingList.Children.Clear();
        foreach (var c in s.Upcoming)
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
            var num = new TextBlock { Text = c.Number, FontSize = 36, FontWeight = FontWeights.Black, Width = 110 };
            var when = new TextBlock { Text = c.ProjectedText, FontSize = 32, Foreground = Dim, Margin = new Thickness(16, 0, 0, 0) };
            DockPanel.SetDock(num, Dock.Left);
            DockPanel.SetDock(when, Dock.Right);
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = c.Title, FontSize = 32, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!isAll && c.Instruction.Length > 0)
                text.Children.Add(new TextBlock { Text = c.Instruction, FontSize = 28, Foreground = deptBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(num);
            row.Children.Add(when);
            row.Children.Add(text);
            UpcomingList.Children.Add(row);
        }

        // atraso
        DelayText.Text = s.ShowDelay.Length > 0 ? s.ShowDelay : "—";
        DelayText.Foreground = s.ShowDelaySign > 0 ? LiveRed : s.ShowDelaySign < 0 ? OkGreen : White;

        // flash no GO
        var now = DateTime.UtcNow;
        if (_lastSeq >= 0 && s.GoSequence != _lastSeq) _flashUntil = now.AddMilliseconds(350);
        _lastSeq = s.GoSequence;
        Flash.Opacity = now < _flashUntil ? 0.3 : 0;
    }

    private void FillInstruction(Border box, TextBlock text, UniformGrid depts, CueInfo? cue, bool isAll,
        IReadOnlyDictionary<string, string> labels, double nameSize, double valueSize)
    {
        box.Visibility = isAll ? Visibility.Collapsed : Visibility.Visible;
        depts.Visibility = isAll ? Visibility.Visible : Visibility.Collapsed;
        if (!isAll)
        {
            var has = cue is not null && cue.Instruction.Length > 0;
            text.Text = cue is null ? "" : has ? cue.Instruction : L(labels, "noInstruction", "Sem indicações");
            text.Foreground = has ? White : Dim;
            text.FontWeight = has ? FontWeights.ExtraBold : FontWeights.Normal;
            return;
        }

        // vista geral: só reconstrói se o conteúdo mudou
        var lines = cue?.Departments.Where(d => d.Value.Length > 0).ToList() ?? new();
        var sig = string.Join("|", lines.Select(l => l.Name + "=" + l.Value + "=" + l.Color));
        if (depts.Tag as string == sig) return;
        depts.Tag = sig;
        depts.Children.Clear();
        foreach (var l in lines)
        {
            var b = new Border
            {
                BorderBrush = BrushFrom(l.Color, White),
                BorderThickness = new Thickness(10, 0, 0, 0),
                Padding = new Thickness(16, 2, 8, 2),
                Margin = new Thickness(0, 0, 14, 14),
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = l.Name.ToUpperInvariant(), FontSize = nameSize * 0.8, Foreground = Dim, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = l.Value, FontSize = valueSize, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, MaxHeight = valueSize * 2.6, TextTrimming = TextTrimming.CharacterEllipsis });
            b.Child = sp;
            depts.Children.Add(b);
        }
    }
}
