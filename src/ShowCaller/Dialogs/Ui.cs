using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ShowCaller.Core.Util;

namespace ShowCaller.Dialogs;

/// <summary>Pequenos ajudantes para construir janelas em código com o tema escuro.</summary>
internal static class Ui
{
    public static Window Dialog(string title, double w, double h, Window? owner)
    {
        var win = new Window
        {
            Title = title,
            Width = w,
            Height = h,
            Owner = owner,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.CanResize,
        };
        win.SetResourceReference(FrameworkElement.StyleProperty, "DarkWindow");
        return win;
    }

    public static TextBlock Text(string text, double size = 13, bool bold = false, bool dim = false)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        if (bold) t.FontWeight = FontWeights.SemiBold;
        if (dim) t.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        return t;
    }

    public static Button Button(string text, RoutedEventHandler click, double minWidth = 90)
    {
        var b = new Button { Content = text, MinWidth = minWidth, Margin = new Thickness(0, 0, 8, 0) };
        b.Click += click;
        return b;
    }

    public static TextBox Box(string text, double width = double.NaN)
        => new() { Text = text, Width = width, MinHeight = 26 };

    public static CheckBox Check(string text, bool value)
        => new() { Content = text, IsChecked = value, Margin = new Thickness(0, 4, 0, 4) };

    /// <summary>Linha "rótulo : controlo".</summary>
    public static Grid Row(string label, UIElement control, double labelWidth = 260)
    {
        var g = new Grid { Margin = new Thickness(0, 5, 0, 5) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var l = Text(label);
        Grid.SetColumn(l, 0);
        Grid.SetColumn(control, 1);
        g.Children.Add(l);
        g.Children.Add(control);
        return g;
    }

    public static StackPanel HStack(params UIElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    public static StackPanel VStack(double margin = 16)
        => new() { Margin = new Thickness(margin) };

    /// <summary>Rodapé com botões alinhados à direita.</summary>
    public static Border Footer(params Button[] buttons)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var b in buttons) p.Children.Add(b);
        var border = new Border { Padding = new Thickness(16, 10, 8, 10), Child = p, BorderThickness = new Thickness(0, 1, 0, 0) };
        border.SetResourceReference(Border.BackgroundProperty, "Panel");
        border.SetResourceReference(Border.BorderBrushProperty, "Line");
        return border;
    }

    /// <summary>Corpo com rodapé fixo em baixo.</summary>
    public static DockPanel Layout(UIElement body, Border footer)
    {
        var d = new DockPanel();
        DockPanel.SetDock(footer, Dock.Bottom);
        d.Children.Add(footer);
        d.Children.Add(body);
        return d;
    }

    public static ScrollViewer Scroll(UIElement content)
        => new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    public static Border Swatch(string hex, double size = 18)
    {
        var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 8, 0) };
        try { b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); } catch { b.Background = Brushes.Gray; }
        return b;
    }

    public static MessageBoxResult Ask(Window? owner, string text, MessageBoxButton buttons = MessageBoxButton.YesNo, MessageBoxImage img = MessageBoxImage.Question)
        => owner is null ? MessageBox.Show(text, "SHOWCALLER", buttons, img) : MessageBox.Show(owner, text, "SHOWCALLER", buttons, img);

    public static void Info(Window? owner, string text) => Ask(owner, text, MessageBoxButton.OK, MessageBoxImage.Information);
    public static void Error(Window? owner, string text) => Ask(owner, text, MessageBoxButton.OK, MessageBoxImage.Warning);

    public static string T(string key) => Loc.T(key);
}
