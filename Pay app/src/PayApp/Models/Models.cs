namespace PayApp.Models;

public static class TxTypes
{
    public const string Income = "income";
    public const string Expense = "expense";
}

public static class PaymentMethods
{
    public static readonly string[] All =
    [
        "เงินสด",
        "โอนเงิน",
        "พร้อมเพย์",
        "บัตรเครดิต",
        "บัตรเดบิต",
        "อื่นๆ"
    ];
}

public class Category
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = TxTypes.Expense;
    public string Color { get; set; } = "#64748B";
    public int SortOrder { get; set; }
    public int UsageCount { get; set; }

    public string TypeLabel => Type == TxTypes.Income ? "รายรับ" : "รายจ่าย";
}

public class TransactionItem
{
    public long Id { get; set; }
    public string Type { get; set; } = TxTypes.Expense;
    public decimal Amount { get; set; }
    public long CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryColor { get; set; } = "#64748B";
    public string PaymentMethod { get; set; } = "เงินสด";
    public DateTime Date { get; set; } = DateTime.Today;
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public bool IsIncome => Type == TxTypes.Income;
    public string TypeLabel => IsIncome ? "รายรับ" : "รายจ่าย";
}

public class TransactionFilter
{
    public string? SearchText { get; set; }
    public string? Type { get; set; } // null = all
    public long? CategoryId { get; set; } // null = all
    public string? PaymentMethod { get; set; } // null = all
    public int? Year { get; set; } // null = all time
    public int? Month { get; set; } // null = all months of year
}

public class MonthSummary
{
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }
    public decimal NetBalance => TotalIncome - TotalExpense;
    public int IncomeCount { get; set; }
    public int ExpenseCount { get; set; }
    public int TotalCount => IncomeCount + ExpenseCount;
    public decimal PrevIncome { get; set; }
    public decimal PrevExpense { get; set; }
    public decimal SavingsRate => TotalIncome > 0
        ? Math.Round((TotalIncome - TotalExpense) / TotalIncome * 100m, 1)
        : 0m;
}

public class MonthlyPoint
{
    public int Year { get; set; }
    public int Month { get; set; }
    public string ShortLabel { get; set; } = string.Empty;
    public string FullLabel { get; set; } = string.Empty;
    public decimal Income { get; set; }
    public decimal Expense { get; set; }
    public decimal Net => Income - Expense;
}

public class CategorySlice
{
    public long CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "#64748B";
    public decimal Amount { get; set; }
    public double Percentage { get; set; }
    public int Count { get; set; }
}

public static class DebtTypes
{
    public static readonly string[] All =
    [
        "บัตรเครดิต",
        "ผ่อนสินค้า",
        "สินเชื่อรถ/บ้าน",
        "เงินกู้ธนาคาร",
        "เงินยืมส่วนบุคคล",
        "อื่นๆ"
    ];
}

public static class Frequencies
{
    public const string Once = "once";
    public const string Weekly = "weekly";
    public const string Monthly = "monthly";
    public const string Yearly = "yearly";

    public static string Label(string freq, int? dueDay = null) => freq switch
    {
        Once => "ครั้งเดียว",
        Weekly => "รายสัปดาห์",
        Monthly => dueDay.HasValue ? $"ทุกวันที่ {dueDay.Value} ของเดือน" : "รายเดือน",
        Yearly => "รายปี",
        _ => freq
    };
}

public class DebtItem
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Creditor { get; set; } = string.Empty;
    public string DebtType { get; set; } = "เงินยืมส่วนบุคคล";
    public decimal TotalAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public decimal MonthlyPayment { get; set; }
    public double InterestRate { get; set; }
    public int? DueDay { get; set; }
    public DateTime? NextDueDate { get; set; }
    public string Status { get; set; } = "active"; // active | paid
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int PaymentCount { get; set; }

    public decimal PaidAmount => Math.Max(0, TotalAmount - RemainingAmount);
    public double PaidPercent => TotalAmount > 0 ? Math.Min(100.0, Math.Round((double)(PaidAmount / TotalAmount * 100m), 1)) : 0.0;
    public bool IsPaid => Status == "paid" || RemainingAmount <= 0;
}

public class DebtPaymentItem
{
    public long Id { get; set; }
    public long DebtId { get; set; }
    public long? TransactionId { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaymentDate { get; set; }
    public string PaymentMethod { get; set; } = "โอนเงิน";
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class ScheduledItem
{
    public long Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Type { get; set; } = TxTypes.Expense;
    public decimal Amount { get; set; }
    public long CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryColor { get; set; } = "#64748B";
    public string PaymentMethod { get; set; } = "โอนเงิน";
    public string Frequency { get; set; } = Frequencies.Monthly;
    public int? DueDay { get; set; }
    public DateTime NextDueDate { get; set; } = DateTime.Today;
    public bool IsActive { get; set; } = true;
    public string Note { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public bool IsIncome => Type == TxTypes.Income;
    public string TypeLabel => IsIncome ? "รายรับ" : "รายจ่าย";
    public string FrequencyLabel => Frequencies.Label(Frequency, DueDay);
}

public class UpcomingEvent
{
    public string Kind { get; set; } = "expense"; // debt | income | expense
    public long SourceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime DueDate { get; set; }
    public string Color { get; set; } = "#64748B";
    public int DaysUntil => (DueDate.Date - DateTime.Today).Days;
    public DebtItem? Debt { get; set; }
    public ScheduledItem? Schedule { get; set; }
}
