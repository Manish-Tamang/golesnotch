using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Notch.Core;

namespace Notch.Controls;

public sealed class PageArrow : Border
{
    const string PreviousGlyph = "";
    const string NextGlyph = "";
    const double RestOpacity = 0.4;

    static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    static readonly Brush HoverBrush = Frozen(0x2E);

    readonly TextBlock _glyph = new()
    {
        Text = PreviousGlyph,
        FontFamily = IconFont,
        FontSize = 9,
        Foreground = Brushes.White,
        Opacity = RestOpacity,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public PageArrow()
    {
        Width = 18;
        Height = 18;
        CornerRadius = new CornerRadius(9);
        Background = Brushes.Transparent;
        Cursor = Cursors.Hand;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        Child = _glyph;

        MouseEnter += (_, _) =>
        {
            Background = HoverBrush;
            Motion.To(_glyph, OpacityProperty, 1, 120);
        };
        MouseLeave += (_, _) =>
        {
            Background = Brushes.Transparent;
            Motion.To(_glyph, OpacityProperty, RestOpacity, 160);
        };
        MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Clicked?.Invoke();
        };
    }

    public event Action? Clicked;

    public bool Next
    {
        get => _glyph.Text == NextGlyph;
        set => _glyph.Text = value ? NextGlyph : PreviousGlyph;
    }

    static Brush Frozen(byte alpha)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, 0xFF, 0xFF, 0xFF));
        brush.Freeze();
        return brush;
    }
}
