using System.Windows;
using System.Windows.Media;

namespace FalcoN.Toolkit.Views.Controls;

/// <summary>
/// Könnyű, függőség nélküli mini grafikon (0..Maximum skála) valós mérési előzményekhez.
/// </summary>
public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(IReadOnlyList<double>), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(Sparkline),
        new FrameworkPropertyMetadata(100d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CapacityProperty = DependencyProperty.Register(
        nameof(Capacity), typeof(int), typeof(Sparkline),
        new FrameworkPropertyMetadata(60, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(Brushes.OrangeRed, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Values
    {
        get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public int Capacity
    {
        get => (int)GetValue(CapacityProperty);
        set => SetValue(CapacityProperty, value);
    }

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public Brush? GridBrush
    {
        get => (Brush?)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        // Háttér rácsvonalak (25/50/75%)
        if (GridBrush is not null)
        {
            var gridPen = new Pen(GridBrush, 1);
            gridPen.Freeze();
            for (var i = 1; i <= 3; i++)
            {
                var y = Math.Round(height * i / 4) + 0.5;
                dc.DrawLine(gridPen, new Point(0, y), new Point(width, y));
            }
        }

        var values = Values;
        if (values is null || values.Count < 2)
        {
            return;
        }

        var max = Maximum > 0 ? Maximum : 100;
        var capacity = Math.Max(Capacity, values.Count);
        var step = width / (capacity - 1);
        var startX = width - (values.Count - 1) * step;

        Point ToPoint(int index) => new(
            startX + index * step,
            height - Math.Clamp(values[index] / max, 0, 1) * (height - 2) - 1);

        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(ToPoint(0), false, false);
            for (var i = 1; i < values.Count; i++)
            {
                ctx.LineTo(ToPoint(i), true, true);
            }
        }

        line.Freeze();

        var area = new StreamGeometry();
        using (var ctx = area.Open())
        {
            ctx.BeginFigure(new Point(startX, height), true, true);
            for (var i = 0; i < values.Count; i++)
            {
                ctx.LineTo(ToPoint(i), true, true);
            }

            ctx.LineTo(new Point(width, height), true, true);
        }

        area.Freeze();

        var fill = Stroke.CloneCurrentValue();
        fill.Opacity = 0.12;
        fill.Freeze();
        var pen = new Pen(Stroke, 1.6) { LineJoin = PenLineJoin.Round };
        pen.Freeze();

        dc.DrawGeometry(fill, null, area);
        dc.DrawGeometry(null, pen, line);
    }
}
