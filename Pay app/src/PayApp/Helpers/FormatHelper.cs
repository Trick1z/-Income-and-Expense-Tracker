using System.Globalization;
using System.Windows.Media;

namespace PayApp.Helpers;

public static class FormatHelper
{
    private static readonly string[] ThaiMonthsFull =
    [
        "มกราคม", "กุมภาพันธ์", "มีนาคม", "เมษายน", "พฤษภาคม", "มิถุนายน",
        "กรกฎาคม", "สิงหาคม", "กันยายน", "ตุลาคม", "พฤศจิกายน", "ธันวาคม"
    ];

    private static readonly string[] ThaiMonthsShort =
    [
        "ม.ค.", "ก.พ.", "มี.ค.", "เม.ย.", "พ.ค.", "มิ.ย.",
        "ก.ค.", "ส.ค.", "ก.ย.", "ต.ค.", "พ.ย.", "ธ.ค."
    ];

    public static string Currency(decimal amount, bool showSign = false)
    {
        var abs = Math.Abs(amount).ToString("#,##0.00", CultureInfo.InvariantCulture);
        if (amount < 0) return $"-฿{abs}";
        if (showSign && amount > 0) return $"+฿{abs}";
        return $"฿{abs}";
    }

    public static string CompactCurrency(decimal amount)
    {
        var abs = Math.Abs(amount);
        var sign = amount < 0 ? "-" : "";
        if (abs >= 1_000_000m) return $"{sign}฿{abs / 1_000_000m:0.#}M";
        if (abs >= 1_000m) return $"{sign}฿{abs / 1_000m:0.#}K";
        return $"{sign}฿{abs:0}";
    }

    public static string ThaiDate(DateTime date)
    {
        var buddhistYear = date.Year + 543;
        return $"{date.Day} {ThaiMonthsShort[date.Month - 1]} {buddhistYear}";
    }

    public static string ThaiMonthYear(int year, int month)
    {
        var buddhistYear = year + 543;
        return $"{ThaiMonthsFull[month - 1]} {buddhistYear}";
    }

    public static string ThaiMonthShort(int month) => ThaiMonthsShort[month - 1];

    public static string ThaiMonthFull(int month) => ThaiMonthsFull[month - 1];

    public static SolidColorBrush BrushFromHex(string hex, string fallback = "#64748B")
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
        catch
        {
            var color = (Color)ColorConverter.ConvertFromString(fallback);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }

    public static SolidColorBrush SoftBrushFromHex(string hex, byte alpha = 28)
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            color.A = alpha;
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
        catch
        {
            var brush = new SolidColorBrush(Color.FromArgb(alpha, 100, 116, 139));
            brush.Freeze();
            return brush;
        }
    }

    public static string PercentDelta(decimal current, decimal previous)
    {
        if (previous <= 0 && current <= 0) return "0% เทียบเดือนก่อน";
        if (previous <= 0) return "เพิ่มขึ้นจาก ฿0 เดือนก่อน";
        var delta = (current - previous) / previous * 100m;
        var arrow = delta > 0 ? "▲" : delta < 0 ? "▼" : "•";
        return $"{arrow} {Math.Abs(delta):0.#}% เทียบเดือนก่อน";
    }

    public static (string Text, string ForegroundHex, string BackgroundHex) DueCountdownBadge(DateTime dueDate, bool isCompleted = false)
    {
        if (isCompleted)
            return ("ชำระครบแล้ว", "#059669", "#ECFDF5");

        int days = (dueDate.Date - DateTime.Today).Days;
        if (days < 0)
            return ($"เกินกำหนด {Math.Abs(days)} วัน", "#E11D48", "#FFF1F2");
        if (days == 0)
            return ("ครบกำหนดวันนี้", "#C2410C", "#FFF7ED");
        if (days <= 7)
            return ($"อีก {days} วัน", "#B45309", "#FEF3C7");
        return ($"อีก {days} วัน", "#475569", "#F1F5F9");
    }

    public static DateTime ComputeMonthlyDate(int year, int month, int dueDay)
    {
        int clamped = Math.Max(1, Math.Min(dueDay, DateTime.DaysInMonth(year, month)));
        return new DateTime(year, month, clamped);
    }

    public static DateTime AdvanceNextDate(DateTime currentDue, string frequency, int? dueDay = null)
    {
        return frequency switch
        {
            Models.Frequencies.Weekly => currentDue.Date.AddDays(7),
            Models.Frequencies.Monthly => ComputeMonthlyDate(
                currentDue.AddMonths(1).Year,
                currentDue.AddMonths(1).Month,
                dueDay ?? currentDue.Day),
            Models.Frequencies.Yearly => new DateTime(
                currentDue.Year + 1,
                currentDue.Month,
                Math.Min(currentDue.Day, DateTime.DaysInMonth(currentDue.Year + 1, currentDue.Month))),
            _ => currentDue.Date
        };
    }
}
