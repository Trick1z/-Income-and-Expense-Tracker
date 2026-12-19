using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using PayApp.Helpers;
using PayApp.Models;

namespace PayApp.Controls;

public class DonutChartControl : Canvas
{
    private List<CategorySlice> _slices = [];
    private string _centerTitle = "รวมทั้งหมด";
    private static readonly FontFamily ChartFont = new("Leelawadee UI, Segoe UI, Tahoma");

    public DonutChartControl()
    {
        SizeChanged += (_, _) => Redraw();
        Loaded += (_, _) => Redraw();
    }

    public void SetData(List<CategorySlice> slices, string centerTitle = "รวมรายจ่าย")
    {
        _slices = slices ?? [];
        _centerTitle = centerTitle;
        Redraw();
    }

    private void Redraw()
    {
        Children.Clear();
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size < 60) return;

        double cx = ActualWidth / 2.0;
        double cy = ActualHeight / 2.0;
        double outerR = size / 2.0 - 8;
        double innerR = outerR * 0.62;
        double midR = (outerR + innerR) / 2.0;
        double thickness = outerR - innerR;

        decimal total = _slices.Sum(s => s.Amount);

        if (_slices.Count == 0 || total <= 0)
        {
            var ring = new Ellipse
            {
                Width = midR * 2,
                Height = midR * 2,
                Stroke = FormatHelper.BrushFromHex("#E2E8F0"),
                StrokeThickness = thickness
            };
            SetLeft(ring, cx - midR);
            SetTop(ring, cy - midR);
            Children.Add(ring);

            DrawCenterText(cx, cy, innerR * 1.7, "ไม่มีข้อมูล", "฿0.00");
            return;
        }

        if (_slices.Count == 1)
        {
            var s = _slices[0];
            var ring = new Ellipse
            {
                Width = midR * 2,
                Height = midR * 2,
                Stroke = FormatHelper.BrushFromHex(s.Color),
                StrokeThickness = thickness,
                ToolTip = $"{s.Name}: {FormatHelper.Currency(s.Amount)} (100%)"
            };
            SetLeft(ring, cx - midR);
            SetTop(ring, cy - midR);
            Children.Add(ring);
        }
        else
        {
            double startAngle = -90;
            foreach (var slice in _slices)
            {
                double sweep = (double)(slice.Amount / total) * 360.0;
                if (sweep < 0.8) sweep = 0.8;

                var path = BuildDonutArcPath(cx, cy, outerR, innerR, startAngle, startAngle + sweep);
                var baseBrush = FormatHelper.BrushFromHex(slice.Color);
                path.Fill = baseBrush;
                path.Stroke = Brushes.White;
                path.StrokeThickness = 1.5;
                path.Cursor = System.Windows.Input.Cursors.Hand;
                path.ToolTip = $"{slice.Name}\n{FormatHelper.Currency(slice.Amount)} ({slice.Percentage:0.#}% • {slice.Count} รายการ)";

                var capturedScale = new ScaleTransform(1.0, 1.0, cx, cy);
                path.RenderTransform = capturedScale;
                path.MouseEnter += (_, _) =>
                {
                    capturedScale.ScaleX = 1.04;
                    capturedScale.ScaleY = 1.04;
                };
                path.MouseLeave += (_, _) =>
                {
                    capturedScale.ScaleX = 1.0;
                    capturedScale.ScaleY = 1.0;
                };

                Children.Add(path);
                startAngle += sweep;
            }
        }

        DrawCenterText(cx, cy, innerR * 1.78, _centerTitle, FormatHelper.CompactCurrency(total));
    }

    private void DrawCenterText(double cx, double cy, double maxWidth, string title, string value)
    {
        var panel = new StackPanel
        {
            Width = maxWidth,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = ChartFont,
            FontSize = 11.5,
            Foreground = FormatHelper.BrushFromHex("#64748B"),
            TextAlignment = TextAlignment.Center
        });

        panel.Children.Add(new TextBlock
        {
            Text = value,
            FontFamily = ChartFont,
            FontSize = 16.5,
            FontWeight = FontWeights.Bold,
            Foreground = FormatHelper.BrushFromHex("#0F172A"),
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        });

        panel.Measure(new Size(maxWidth, 80));
        SetLeft(panel, cx - maxWidth / 2.0);
        SetTop(panel, cy - panel.DesiredSize.Height / 2.0);
        Children.Add(panel);
    }

    private static Path BuildDonutArcPath(double cx, double cy, double outerR, double innerR, double startDeg, double endDeg)
    {
        double startRad = startDeg * Math.PI / 180.0;
        double endRad = endDeg * Math.PI / 180.0;
        bool isLargeArc = (endDeg - startDeg) > 180.0;

        Point pOuterStart = new(cx + outerR * Math.Cos(startRad), cy + outerR * Math.Sin(startRad));
        Point pOuterEnd = new(cx + outerR * Math.Cos(endRad), cy + outerR * Math.Sin(endRad));
        Point pInnerEnd = new(cx + innerR * Math.Cos(endRad), cy + innerR * Math.Sin(endRad));
        Point pInnerStart = new(cx + innerR * Math.Cos(startRad), cy + innerR * Math.Sin(startRad));

        var fig = new PathFigure { StartPoint = pOuterStart, IsClosed = true };
        fig.Segments.Add(new ArcSegment(pOuterEnd, new Size(outerR, outerR), 0, isLargeArc, SweepDirection.Clockwise, true));
        fig.Segments.Add(new LineSegment(pInnerEnd, true));
        fig.Segments.Add(new ArcSegment(pInnerStart, new Size(innerR, innerR), 0, isLargeArc, SweepDirection.Counterclockwise, true));

        var geom = new PathGeometry();
        geom.Figures.Add(fig);
        return new Path { Data = geom };
    }
}
