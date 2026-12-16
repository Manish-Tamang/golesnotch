using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Notch.Core;

namespace Notch.Controls;

/// <summary>The row of dots under the open notch. The current page's dot is a short bar.</summary>
public sealed class PageDots : Border
{
    const double DotSize = 4;
    const double ActiveWidth = 14;
    const double DimOpacity = 0.35;
    const double DotPadding = 3;

    public const double Pitch = DotSize + 2 * DotPadding;

    readonly StackPanel _row = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    readonly List<Border> _dots = new();
    readonly List<TranslateTransform> _shifts = new();

    public PageDots()
    {
        Background = Brushes.Transparent;
        Padding = new Thickness(36, 0, 36, 0);
        Child = _row;
    }

    /// <summary>A dot was clicked. The argument is the page index.</summary>
    public event Action<int>? Selected;

    public void SetCount(int count)
    {
        _row.Children.Clear();
        _dots.Clear();
        _shifts.Clear();

        for (int i = 0; i < count; i++)
        {
            var dot = new Border
            {
                Width = DotSize,
                Height = DotSize,
                CornerRadius = new CornerRadius(DotSize / 2),
                Background = Brushes.White,
                Opacity = DimOpacity,
            };

            var shift = new TranslateTransform();

            // A larger invisible area around each dot, so it's easy to click.
            var target = new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(DotPadding, 6, DotPadding, 6),
                Cursor = Cursors.Hand,
                RenderTransform = shift,
                Child = dot,
            };

            int index = i;
            target.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Selected?.Invoke(index);
            };

            _dots.Add(dot);
            _shifts.Add(shift);
            _row.Children.Add(target);
        }

        Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetActive(int index, bool animate)
    {
        for (int i = 0; i < _dots.Count; i++)
        {
            double width = i == index ? ActiveWidth : DotSize;
            double opacity = i == index ? 1 : DimOpacity;

            if (animate)
            {
                Motion.To(_dots[i], WidthProperty, width, 420, Motion.Spring());
                Motion.To(_dots[i], OpacityProperty, opacity, 200);
            }
            else
            {
                Motion.Set(_dots[i], WidthProperty, width);
                Motion.Set(_dots[i], OpacityProperty, opacity);
            }
        }
    }

    public void Spread(double pitch, double shift, bool animate)
    {
        double middle = (_shifts.Count - 1) / 2.0;
        bool spreading = pitch != 0;

        for (int i = 0; i < _shifts.Count; i++)
        {
            double x = (i - middle) * pitch + shift;
            if (!animate)
                Motion.Set(_shifts[i], TranslateTransform.XProperty, x);
            else if (spreading)
                Motion.To(_shifts[i], TranslateTransform.XProperty, x, 200);
            else
                Motion.To(_shifts[i], TranslateTransform.XProperty, x, 320, Motion.Spring());
        }
    }
}
