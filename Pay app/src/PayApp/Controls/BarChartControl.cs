using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using PayApp.Helpers;
using PayApp.Models;

namespace PayApp.Controls;

public class BarChartControl : Canvas
{
    private List<MonthlyPoint> _data = [];

    private static readonly SolidColorBrush IncomeBrush = FormatHelper.BrushFromHex("#10B981");
    private static readonly SolidColorBrush IncomeHoverBrush = FormatHelper.BrushFromHex("#059669");
    private static readonly SolidColorBrush ExpenseBrush = FormatHelper.BrushFromHex("#F43F5E");
    private static readonly SolidColorBrush ExpenseHoverBrush = FormatHelper.BrushFromHex("#E11D48");
    private static readonly SolidColorBrush GridLineBrush = FormatHelper.BrushFromHex("#E2E8F0");
    private static readonly SolidColorBrush LabelBrush = FormatHelper.BrushFromHex("#64748B");
    private static readonly FontFamily ChartFont = new("Leelawadee UI, Segoe UI, Tahoma");

    public BarChartControl()
    {
        ClipToBounds = true;
        SizeChanged += (_, _) => Redraw();
        Loaded += (_, _) => Redraw();
    }

    public void SetData(List<MonthlyPoint> data)
    {
        _data = data ?? [];
        Redraw();
    }

    private void Redraw()
    {
        Children.Clear();
        var w = ActualWidth;
        var h = ActualHeight;
        if (w < 80 || h < 80) return;

        double padLeft = 58;
        double padRight = 14;
        double padTop = 18;
        double padBottom = 34;

        double plotW = w - padLeft - padRight;
        double plotH = h - padTop - padBottom;
        if (plotW <= 10 || plotH <= 10) return;

        if (_data.Count == 0)
        {
            DrawEmptyMessage(w, h);
            return;
        }

        decimal rawMax = _data.Max(d => Math.Max(d.Income, d.Expense));
        if (rawMax <= 0) rawMax = 1000m;
        decimal niceMax = ComputeNiceMax(rawMax);

        // Horizontal gridlines (4 steps)
        const int steps = 4;
        for (int i = 0; i <= steps; i++)
        {
            double frac = (double)i / steps;
            double y = padTop + plotH - frac * plotH;

            var line = new Line
            {
                X1 = padLeft,
                X2 = w - padRight,
                Y1 = y,
                Y2 = y,
                Stroke = GridLineBrush,
                StrokeThickness = i == 0 ? 1.2 : 0.8,
                StrokeDashArray = i == 0 ? null : new DoubleCollection([4, 4])
            };
            Children.Add(line);

            var tickVal = niceMax * (decimal)frac;
            var label = new TextBlock
            {
                Text = FormatHelper.CompactCurrency(tickVal),
                Foreground = LabelBrush,
                FontFamily = ChartFont,
                FontSize = 11,
                TextAlignment = TextAlignment.Right,
                Width = padLeft - 8
            };
            SetLeft(label, 0);
            SetTop(label, y - 8);
            Children.Add(label);
        }

        double slotW = plotW / _data.Count;
        double maxBarW = _data.Count > 8 ? 14 : 24;
        double barW = Math.Max(4, Math.Min(maxBarW, slotW * 0.30));
        double gap = Math.Max(2, Math.Min(6, slotW * 0.08));

        foreach (var (point, idx) in _data.Select((p, i) => (p, i)))
        {
            double centerX = padLeft + slotW * idx + slotW / 2.0;
            double groupW = barW * 2 + gap;
            double incX = centerX - groupW / 2.0;
            double expX = incX + barW + gap;

            string tooltipText =
                $"{point.FullLabel}\n" +
                $"รายรับ: {FormatHelper.Currency(point.Income)}\n" +
                $"รายจ่าย: {FormatHelper.Currency(point.Expense)}\n" +
                $"คงเหลือ: {FormatHelper.Currency(point.Net, showSign: true)}";

            // Income bar
            double incH = (double)(point.Income / niceMax) * plotH;
            if (point.Income > 0 && incH < 3) incH = 3;
            if (incH > 0)
            {
                var incRect = CreateBar(barW, incH, IncomeBrush, IncomeHoverBrush, tooltipText);
                SetLeft(incRect, incX);
                SetTop(incRect, padTop + plotH - incH);
                Children.Add(incRect);
            }

            // Expense bar
            double expH = (double)(point.Expense / niceMax) * plotH;
            if (point.Expense > 0 && expH < 3) expH = 3;
            if (expH > 0)
            {
                var expRect = CreateBar(barW, expH, ExpenseBrush, ExpenseHoverBrush, tooltipText);
                SetLeft(expRect, expX);
                SetTop(expRect, padTop + plotH - expH);
                Children.Add(expRect);
            }

            // X-axis label
            var xLabel = new TextBlock
            {
                Text = point.ShortLabel,
                Foreground = LabelBrush,
                FontFamily = ChartFont,
                FontSize = 11.5,
                TextAlignment = TextAlignment.Center,
                Width = slotW
            };
            SetLeft(xLabel, centerX - slotW / 2.0);
            SetTop(xLabel, padTop + plotH + 8);
            Children.Add(xLabel);
        }
    }

    private static Rectangle CreateBar(
        double width, double height,
        SolidColorBrush normal, SolidColorBrush hover,
        string tooltip)
    {
        var rect = new Rectangle
        {
            Width = width,
            Height = height,
            Fill = normal,
            RadiusX = Math.Min(4, width / 2.5),
            RadiusY = Math.Min(4, width / 2.5),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = tooltip
        };
        rect.MouseEnter += (_, _) => rect.Fill = hover;
        rect.MouseLeave += (_, _) => rect.Fill = normal;
        return rect;
    }

    private void DrawEmptyMessage(double w, double h)
    {
        var tb = new TextBlock
        {
            Text = "ยังไม่มีข้อมูลสำหรับแสดงกราฟ",
            Foreground = LabelBrush,
            FontFamily = ChartFont,
            FontSize = 13
        };
        tb.Measure(new Size(w, h));
        SetLeft(tb, (w - tb.DesiredSize.Width) / 2);
        SetTop(tb, (h - tb.DesiredSize.Height) / 2);
        Children.Add(tb);
    }

    private static decimal ComputeNiceMax(decimal value)
    {
        if (value <= 0) return 1000m;
        double exp = Math.Floor(Math.Log10((double)value));
        double pow = Math.Pow(10, exp);
        double frac = (double)value / pow;
        double niceFrac = frac switch
        {
            <= 1.0 => 1.0,
            <= 2.0 => 2.0,
            <= 2.5 => 2.5,
            <= 5.0 => 5.0,
            _ => 10.0
        };
        return (decimal)(niceFrac * pow);
    }
}
