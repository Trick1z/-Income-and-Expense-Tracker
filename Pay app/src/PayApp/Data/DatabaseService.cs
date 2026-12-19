using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Data.Sqlite;
using PayApp.Helpers;
using PayApp.Models;

namespace PayApp.Data;

public class DatabaseService
{
    public string DbPath { get; }
    private readonly string _connectionString;

    public DatabaseService(string? customDbPath = null)
    {
        DbPath = customDbPath ?? ResolveDefaultDbPath();
        var dir = Path.GetDirectoryName(DbPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();

        Initialize();
    }

    private static string ResolveDefaultDbPath()
    {
        var exeDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
        var candidate = Path.Combine(exeDir, "payapp.db");
        try
        {
            var testFile = Path.Combine(exeDir, $".write_test_{Guid.NewGuid():N}");
            File.WriteAllText(testFile, "ok");
            File.Delete(testFile);
            return candidate;
        }
        catch
        {
            var appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PayApp");
            Directory.CreateDirectory(appData);
            return Path.Combine(appData, "payapp.db");
        }
    }

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    public void Initialize()
    {
        using var conn = OpenConnection();
        using (var walCmd = conn.CreateCommand())
        {
            walCmd.CommandText = "PRAGMA journal_mode = WAL;";
            walCmd.ExecuteNonQuery();
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS categories (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT NOT NULL,
                    type TEXT NOT NULL CHECK(type IN ('income', 'expense')),
                    color TEXT NOT NULL DEFAULT '#64748B',
                    sort_order INTEGER NOT NULL DEFAULT 0,
                    UNIQUE(name, type)
                );

                CREATE TABLE IF NOT EXISTS transactions (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    type TEXT NOT NULL CHECK(type IN ('income', 'expense')),
                    amount_satang INTEGER NOT NULL CHECK(amount_satang > 0),
                    category_id INTEGER NOT NULL,
                    payment_method TEXT NOT NULL DEFAULT 'เงินสด',
                    tx_date TEXT NOT NULL,
                    note TEXT NOT NULL DEFAULT '',
                    created_at TEXT NOT NULL,
                    updated_at TEXT NOT NULL,
                    FOREIGN KEY (category_id) REFERENCES categories(id) ON DELETE RESTRICT
                );

                CREATE INDEX IF NOT EXISTS idx_transactions_date ON transactions(tx_date);
                CREATE INDEX IF NOT EXISTS idx_transactions_type ON transactions(type);
                CREATE INDEX IF NOT EXISTS idx_transactions_category ON transactions(category_id);

                CREATE TABLE IF NOT EXISTS debts (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT NOT NULL,
                    creditor TEXT NOT NULL DEFAULT '',
                    debt_type TEXT NOT NULL DEFAULT 'เงินยืมส่วนบุคคล',
                    total_amount_satang INTEGER NOT NULL CHECK(total_amount_satang > 0),
                    remaining_satang INTEGER NOT NULL CHECK(remaining_satang >= 0),
                    monthly_payment_satang INTEGER NOT NULL DEFAULT 0,
                    interest_rate REAL NOT NULL DEFAULT 0,
                    due_day INTEGER,
                    next_due_date TEXT,
                    status TEXT NOT NULL DEFAULT 'active' CHECK(status IN ('active', 'paid')),
                    note TEXT NOT NULL DEFAULT '',
                    created_at TEXT NOT NULL,
                    updated_at TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS debt_payments (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    debt_id INTEGER NOT NULL,
                    transaction_id INTEGER,
                    amount_satang INTEGER NOT NULL CHECK(amount_satang > 0),
                    payment_date TEXT NOT NULL,
                    payment_method TEXT NOT NULL DEFAULT 'โอนเงิน',
                    note TEXT NOT NULL DEFAULT '',
                    created_at TEXT NOT NULL,
                    FOREIGN KEY (debt_id) REFERENCES debts(id) ON DELETE CASCADE,
                    FOREIGN KEY (transaction_id) REFERENCES transactions(id) ON DELETE SET NULL
                );

                CREATE TABLE IF NOT EXISTS scheduled_items (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    title TEXT NOT NULL,
                    type TEXT NOT NULL CHECK(type IN ('income', 'expense')),
                    amount_satang INTEGER NOT NULL CHECK(amount_satang > 0),
                    category_id INTEGER NOT NULL,
                    payment_method TEXT NOT NULL DEFAULT 'โอนเงิน',
                    frequency TEXT NOT NULL CHECK(frequency IN ('once', 'weekly', 'monthly', 'yearly')),
                    due_day INTEGER,
                    next_due_date TEXT NOT NULL,
                    is_active INTEGER NOT NULL DEFAULT 1,
                    note TEXT NOT NULL DEFAULT '',
                    created_at TEXT NOT NULL,
                    updated_at TEXT NOT NULL,
                    FOREIGN KEY (category_id) REFERENCES categories(id) ON DELETE RESTRICT
                );

                CREATE INDEX IF NOT EXISTS idx_debt_payments_debt ON debt_payments(debt_id);
                CREATE INDEX IF NOT EXISTS idx_scheduled_due ON scheduled_items(next_due_date);
                """;
            cmd.ExecuteNonQuery();
        }

        SeedDefaultCategories(conn);
    }

    private static void SeedDefaultCategories(SqliteConnection conn)
    {
        using var countCmd = conn.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM categories;";
        var count = Convert.ToInt64(countCmd.ExecuteScalar());
        if (count > 0) return;

        var defaults = new (string Name, string Type, string Color, int Order)[]
        {
            // Income
            ("เงินเดือน", TxTypes.Income, "#10B981", 1),
            ("โบนัส/ค่าล่วงเวลา", TxTypes.Income, "#059669", 2),
            ("ขายของ/ธุรกิจ", TxTypes.Income, "#0EA5E9", 3),
            ("การลงทุน/ปันผล", TxTypes.Income, "#6366F1", 4),
            ("รายรับอื่นๆ", TxTypes.Income, "#14B8A6", 5),

            // Expense
            ("อาหารและเครื่องดื่ม", TxTypes.Expense, "#F43F5E", 1),
            ("เดินทาง/ค่าน้ำมัน", TxTypes.Expense, "#F97316", 2),
            ("ที่พัก/ค่าน้ำ-ค่าไฟ", TxTypes.Expense, "#8B5CF6", 3),
            ("ช้อปปิ้ง/ของใช้", TxTypes.Expense, "#EC4899", 4),
            ("สุขภาพ/ยา", TxTypes.Expense, "#EF4444", 5),
            ("บันเทิง/ท่องเที่ยว", TxTypes.Expense, "#06B6D4", 6),
            ("การศึกษา", TxTypes.Expense, "#3B82F6", 7),
            ("ผ่อนชำระ/หนี้สิน", TxTypes.Expense, "#A855F7", 8),
            ("รายจ่ายอื่นๆ", TxTypes.Expense, "#64748B", 9),
        };

        using var tx = conn.BeginTransaction();
        using var insert = conn.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = """
            INSERT INTO categories (name, type, color, sort_order)
            VALUES ($name, $type, $color, $order);
            """;
        var pName = insert.Parameters.Add("$name", SqliteType.Text);
        var pType = insert.Parameters.Add("$type", SqliteType.Text);
        var pColor = insert.Parameters.Add("$color", SqliteType.Text);
        var pOrder = insert.Parameters.Add("$order", SqliteType.Integer);

        foreach (var item in defaults)
        {
            pName.Value = item.Name;
            pType.Value = item.Type;
            pColor.Value = item.Color;
            pOrder.Value = item.Order;
            insert.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private static long ToSatang(decimal amount) =>
        (long)Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);

    private static decimal FromSatang(long satang) => satang / 100m;

    // ───────────────────────── Categories ─────────────────────────

    public List<Category> GetCategories(string? type = null)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        var where = string.IsNullOrWhiteSpace(type) ? "" : "WHERE c.type = $type";
        cmd.CommandText = $"""
            SELECT c.id, c.name, c.type, c.color, c.sort_order,
                   COUNT(t.id) AS usage_count
            FROM categories c
            LEFT JOIN transactions t ON t.category_id = c.id
            {where}
            GROUP BY c.id
            ORDER BY c.type DESC, c.sort_order ASC, c.name ASC;
            """;
        if (!string.IsNullOrWhiteSpace(type))
        {
            cmd.Parameters.AddWithValue("$type", type);
        }

        var result = new List<Category>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Category
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                Type = reader.GetString(2),
                Color = reader.GetString(3),
                SortOrder = reader.GetInt32(4),
                UsageCount = reader.GetInt32(5)
            });
        }
        return result;
    }

    public long AddCategory(string name, string type, string color)
    {
        name = name.Trim();
        if (string.IsNullOrEmpty(name))
            throw new ArgumentException("กรุณากรอกชื่อหมวดหมู่");

        using var conn = OpenConnection();
        using var maxCmd = conn.CreateCommand();
        maxCmd.CommandText = "SELECT COALESCE(MAX(sort_order), 0) + 1 FROM categories WHERE type = $type;";
        maxCmd.Parameters.AddWithValue("$type", type);
        var nextOrder = Convert.ToInt32(maxCmd.ExecuteScalar());

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO categories (name, type, color, sort_order)
            VALUES ($name, $type, $color, $order);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$type", type);
        cmd.Parameters.AddWithValue("$color", color);
        cmd.Parameters.AddWithValue("$order", nextOrder);
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    public void UpdateCategory(long id, string name, string color)
    {
        name = name.Trim();
        if (string.IsNullOrEmpty(name))
            throw new ArgumentException("กรุณากรอกชื่อหมวดหมู่");

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE categories
            SET name = $name, color = $color
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$color", color);
        cmd.ExecuteNonQuery();
    }

    public void DeleteCategory(long id)
    {
        using var conn = OpenConnection();
        using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = "SELECT COUNT(*) FROM transactions WHERE category_id = $id;";
        checkCmd.Parameters.AddWithValue("$id", id);
        var used = Convert.ToInt64(checkCmd.ExecuteScalar());
        if (used > 0)
            throw new InvalidOperationException($"ไม่สามารถลบหมวดหมู่นี้ได้ เพราะมีรายการใช้งานอยู่ {used} รายการ");

        using var checkSched = conn.CreateCommand();
        checkSched.CommandText = "SELECT COUNT(*) FROM scheduled_items WHERE category_id = $id;";
        checkSched.Parameters.AddWithValue("$id", id);
        var usedSched = Convert.ToInt64(checkSched.ExecuteScalar());
        if (usedSched > 0)
            throw new InvalidOperationException($"ไม่สามารถลบหมวดหมู่นี้ได้ เพราะมีกำหนดการรายรับ-รายจ่ายใช้งานอยู่ {usedSched} รายการ");

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM categories WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    // ───────────────────────── Transactions ─────────────────────────

    public List<TransactionItem> GetTransactions(TransactionFilter? filter = null, int? limit = null)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();

        var clauses = new List<string>();
        if (filter != null)
        {
            if (!string.IsNullOrWhiteSpace(filter.Type))
            {
                clauses.Add("t.type = $type");
                cmd.Parameters.AddWithValue("$type", filter.Type);
            }
            if (filter.CategoryId.HasValue)
            {
                clauses.Add("t.category_id = $catId");
                cmd.Parameters.AddWithValue("$catId", filter.CategoryId.Value);
            }
            if (!string.IsNullOrWhiteSpace(filter.PaymentMethod))
            {
                clauses.Add("t.payment_method = $payment");
                cmd.Parameters.AddWithValue("$payment", filter.PaymentMethod);
            }
            if (filter.Year.HasValue && filter.Month.HasValue)
            {
                var start = new DateTime(filter.Year.Value, filter.Month.Value, 1);
                var end = start.AddMonths(1);
                clauses.Add("t.tx_date >= $startDate AND t.tx_date < $endDate");
                cmd.Parameters.AddWithValue("$startDate", start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("$endDate", end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
            else if (filter.Year.HasValue)
            {
                var start = new DateTime(filter.Year.Value, 1, 1);
                var end = start.AddYears(1);
                clauses.Add("t.tx_date >= $startDate AND t.tx_date < $endDate");
                cmd.Parameters.AddWithValue("$startDate", start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cmd.Parameters.AddWithValue("$endDate", end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            }
            if (!string.IsNullOrWhiteSpace(filter.SearchText))
            {
                clauses.Add("(t.note LIKE $search OR c.name LIKE $search OR t.payment_method LIKE $search)");
                cmd.Parameters.AddWithValue("$search", $"%{filter.SearchText.Trim()}%");
            }
        }

        var whereSql = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : "";
        var limitSql = limit.HasValue ? $"LIMIT {limit.Value}" : "";

        cmd.CommandText = $"""
            SELECT t.id, t.type, t.amount_satang, t.category_id,
                   c.name, c.color, t.payment_method, t.tx_date,
                   t.note, t.created_at, t.updated_at
            FROM transactions t
            INNER JOIN categories c ON c.id = t.category_id
            {whereSql}
            ORDER BY t.tx_date DESC, t.id DESC
            {limitSql};
            """;

        var list = new List<TransactionItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new TransactionItem
            {
                Id = reader.GetInt64(0),
                Type = reader.GetString(1),
                Amount = FromSatang(reader.GetInt64(2)),
                CategoryId = reader.GetInt64(3),
                CategoryName = reader.GetString(4),
                CategoryColor = reader.GetString(5),
                PaymentMethod = reader.GetString(6),
                Date = DateTime.ParseExact(reader.GetString(7), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Note = reader.GetString(8),
                CreatedAt = DateTime.Parse(reader.GetString(9), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                UpdatedAt = DateTime.Parse(reader.GetString(10), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return list;
    }

    public long AddTransaction(TransactionItem item)
    {
        if (item.Amount <= 0)
            throw new ArgumentException("จำนวนเงินต้องมากกว่า 0");

        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO transactions (type, amount_satang, category_id, payment_method, tx_date, note, created_at, updated_at)
            VALUES ($type, $satang, $catId, $payment, $txDate, $note, $created, $updated);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$type", item.Type);
        cmd.Parameters.AddWithValue("$satang", ToSatang(item.Amount));
        cmd.Parameters.AddWithValue("$catId", item.CategoryId);
        cmd.Parameters.AddWithValue("$payment", string.IsNullOrWhiteSpace(item.PaymentMethod) ? "เงินสด" : item.PaymentMethod.Trim());
        cmd.Parameters.AddWithValue("$txDate", item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$note", item.Note?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("$created", now);
        cmd.Parameters.AddWithValue("$updated", now);
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    public void UpdateTransaction(TransactionItem item)
    {
        if (item.Amount <= 0)
            throw new ArgumentException("จำนวนเงินต้องมากกว่า 0");

        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE transactions
            SET type = $type,
                amount_satang = $satang,
                category_id = $catId,
                payment_method = $payment,
                tx_date = $txDate,
                note = $note,
                updated_at = $updated
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", item.Id);
        cmd.Parameters.AddWithValue("$type", item.Type);
        cmd.Parameters.AddWithValue("$satang", ToSatang(item.Amount));
        cmd.Parameters.AddWithValue("$catId", item.CategoryId);
        cmd.Parameters.AddWithValue("$payment", string.IsNullOrWhiteSpace(item.PaymentMethod) ? "เงินสด" : item.PaymentMethod.Trim());
        cmd.Parameters.AddWithValue("$txDate", item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$note", item.Note?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("$updated", now);
        cmd.ExecuteNonQuery();
    }

    public void DeleteTransaction(long id)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM transactions WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    // ───────────────────────── Analytics ─────────────────────────

    public MonthSummary GetMonthSummary(int year, int month)
    {
        using var conn = OpenConnection();
        var (inc, exp, incCount, expCount) = GetRangeTotals(conn,
            new DateTime(year, month, 1),
            new DateTime(year, month, 1).AddMonths(1));

        var prevStart = new DateTime(year, month, 1).AddMonths(-1);
        var (prevInc, prevExp, _, _) = GetRangeTotals(conn, prevStart, prevStart.AddMonths(1));

        return new MonthSummary
        {
            Year = year,
            Month = month,
            TotalIncome = inc,
            TotalExpense = exp,
            IncomeCount = incCount,
            ExpenseCount = expCount,
            PrevIncome = prevInc,
            PrevExpense = prevExp
        };
    }

    private static (decimal Income, decimal Expense, int IncomeCount, int ExpenseCount) GetRangeTotals(
        SqliteConnection conn, DateTime start, DateTime end)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                COALESCE(SUM(CASE WHEN type = 'income' THEN amount_satang ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN type = 'expense' THEN amount_satang ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN type = 'income' THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN type = 'expense' THEN 1 ELSE 0 END), 0)
            FROM transactions
            WHERE tx_date >= $start AND tx_date < $end;
            """;
        cmd.Parameters.AddWithValue("$start", start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$end", end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        using var reader = cmd.ExecuteReader();
        if (reader.Read())
        {
            return (
                FromSatang(reader.GetInt64(0)),
                FromSatang(reader.GetInt64(1)),
                reader.GetInt32(2),
                reader.GetInt32(3)
            );
        }
        return (0, 0, 0, 0);
    }

    public List<MonthlyPoint> GetMonthlySeries(int endYear, int endMonth, int monthsCount = 6)
    {
        using var conn = OpenConnection();
        var list = new List<MonthlyPoint>();
        var endStart = new DateTime(endYear, endMonth, 1);

        for (int i = monthsCount - 1; i >= 0; i--)
        {
            var dt = endStart.AddMonths(-i);
            var (inc, exp, _, _) = GetRangeTotals(conn, dt, dt.AddMonths(1));
            list.Add(new MonthlyPoint
            {
                Year = dt.Year,
                Month = dt.Month,
                ShortLabel = FormatHelper.ThaiMonthShort(dt.Month),
                FullLabel = FormatHelper.ThaiMonthYear(dt.Year, dt.Month),
                Income = inc,
                Expense = exp
            });
        }
        return list;
    }

    public List<MonthlyPoint> GetYearlySeries(int year)
    {
        using var conn = OpenConnection();
        var list = new List<MonthlyPoint>();
        for (int m = 1; m <= 12; m++)
        {
            var dt = new DateTime(year, m, 1);
            var (inc, exp, _, _) = GetRangeTotals(conn, dt, dt.AddMonths(1));
            list.Add(new MonthlyPoint
            {
                Year = year,
                Month = m,
                ShortLabel = FormatHelper.ThaiMonthShort(m),
                FullLabel = FormatHelper.ThaiMonthYear(year, m),
                Income = inc,
                Expense = exp
            });
        }
        return list;
    }

    public List<CategorySlice> GetCategoryBreakdown(int year, int month, string type)
    {
        var start = new DateTime(year, month, 1);
        var end = start.AddMonths(1);

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT c.id, c.name, c.color, SUM(t.amount_satang) AS total, COUNT(t.id) AS cnt
            FROM transactions t
            INNER JOIN categories c ON c.id = t.category_id
            WHERE t.type = $type AND t.tx_date >= $start AND t.tx_date < $end
            GROUP BY c.id
            ORDER BY total DESC;
            """;
        cmd.Parameters.AddWithValue("$type", type);
        cmd.Parameters.AddWithValue("$start", start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$end", end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var slices = new List<CategorySlice>();
        decimal grandTotal = 0;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var amt = FromSatang(reader.GetInt64(3));
            grandTotal += amt;
            slices.Add(new CategorySlice
            {
                CategoryId = reader.GetInt64(0),
                Name = reader.GetString(1),
                Color = reader.GetString(2),
                Amount = amt,
                Count = reader.GetInt32(4)
            });
        }

        if (grandTotal > 0)
        {
            foreach (var s in slices)
            {
                s.Percentage = Math.Round((double)(s.Amount / grandTotal * 100m), 1);
            }
        }
        return slices;
    }

    public List<int> GetAvailableYears()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT CAST(substr(tx_date, 1, 4) AS INTEGER) FROM transactions ORDER BY 1 DESC;";
        var years = new HashSet<int> { DateTime.Today.Year };
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (!reader.IsDBNull(0)) years.Add(reader.GetInt32(0));
        }
        return years.OrderByDescending(y => y).ToList();
    }

    public long GetTotalTransactionCount()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM transactions;";
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    // ───────────────────────── Export & Backup ─────────────────────────

    public int ExportToCsv(string filePath, TransactionFilter? filter = null)
    {
        var items = GetTransactions(filter);
        var sb = new StringBuilder();
        sb.AppendLine("วันที่,ประเภท,หมวดหมู่,จำนวนเงิน,ช่องทางชำระเงิน,หมายเหตุ");

        foreach (var tx in items)
        {
            var dateStr = tx.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var typeStr = tx.TypeLabel;
            var amtStr = tx.Amount.ToString("0.00", CultureInfo.InvariantCulture);
            sb.AppendLine(string.Join(",",
                CsvEscape(dateStr),
                CsvEscape(typeStr),
                CsvEscape(tx.CategoryName),
                CsvEscape(amtStr),
                CsvEscape(tx.PaymentMethod),
                CsvEscape(tx.Note)));
        }

        // UTF-8 with BOM so Microsoft Excel renders Thai characters cleanly
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        return items.Count;
    }

    private static string CsvEscape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }

    public void BackupDatabase(string targetPath)
    {
        var fullTarget = Path.GetFullPath(targetPath);
        if (string.Equals(fullTarget, Path.GetFullPath(DbPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ไม่สามารถสำรองทับไฟล์ฐานข้อมูลที่กำลังใช้งานอยู่ได้ กรุณาเลือกชื่อไฟล์อื่น");

        using var source = OpenConnection();
        var destBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = targetPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        if (File.Exists(targetPath))
        {
            File.Delete(targetPath);
        }

        using var dest = new SqliteConnection(destBuilder);
        dest.Open();
        source.BackupDatabase(dest);
    }

    public string RestoreDatabase(string sourcePath)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("ไม่พบไฟล์ฐานข้อมูลที่เลือก", sourcePath);

        if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(DbPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ไฟล์ที่เลือกเป็นฐานข้อมูลที่กำลังใช้งานอยู่แล้ว");

        // Validate schema first in read-only mode
        var verifyStr = new SqliteConnectionStringBuilder
        {
            DataSource = sourcePath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();

        using (var verify = new SqliteConnection(verifyStr))
        {
            verify.Open();
            using var cmd = verify.CreateCommand();
            cmd.CommandText = """
                SELECT COUNT(*) FROM sqlite_master
                WHERE type='table' AND name IN ('categories', 'transactions');
                """;
            var tables = Convert.ToInt64(cmd.ExecuteScalar());
            if (tables < 2)
                throw new InvalidOperationException("ไฟล์ที่เลือกไม่ใช่ฐานข้อมูล PayApp ที่ถูกต้อง");
        }

        // Make a safety backup of current DB
        var dir = Path.GetDirectoryName(DbPath) ?? ".";
        var safetyPath = Path.Combine(dir, $"payapp.before-restore-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        if (File.Exists(DbPath))
        {
            BackupDatabase(safetyPath);
        }

        SqliteConnection.ClearAllPools();

        // Remove WAL/SHM files to avoid stale journal frames
        var walPath = DbPath + "-wal";
        var shmPath = DbPath + "-shm";
        if (File.Exists(walPath)) File.Delete(walPath);
        if (File.Exists(shmPath)) File.Delete(shmPath);

        File.Copy(sourcePath, DbPath, overwrite: true);
        Initialize();
        return safetyPath;
    }

    // ───────────────────────── Debts ─────────────────────────

    public List<DebtItem> GetDebts()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT d.id, d.name, d.creditor, d.debt_type,
                   d.total_amount_satang, d.remaining_satang, d.monthly_payment_satang,
                   d.interest_rate, d.due_day, d.next_due_date, d.status, d.note,
                   d.created_at, d.updated_at,
                   COUNT(p.id) AS payment_count
            FROM debts d
            LEFT JOIN debt_payments p ON p.debt_id = d.id
            GROUP BY d.id
            ORDER BY CASE WHEN d.status = 'active' THEN 0 ELSE 1 END,
                     CASE WHEN d.next_due_date IS NULL THEN '9999-12-31' ELSE d.next_due_date END ASC,
                     d.id DESC;
            """;

        var list = new List<DebtItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new DebtItem
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                Creditor = reader.GetString(2),
                DebtType = reader.GetString(3),
                TotalAmount = FromSatang(reader.GetInt64(4)),
                RemainingAmount = FromSatang(reader.GetInt64(5)),
                MonthlyPayment = FromSatang(reader.GetInt64(6)),
                InterestRate = reader.GetDouble(7),
                DueDay = reader.IsDBNull(8) ? null : reader.GetInt32(8),
                NextDueDate = reader.IsDBNull(9) ? null : DateTime.ParseExact(reader.GetString(9), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Status = reader.GetString(10),
                Note = reader.GetString(11),
                CreatedAt = DateTime.Parse(reader.GetString(12), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                UpdatedAt = DateTime.Parse(reader.GetString(13), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                PaymentCount = reader.GetInt32(14)
            });
        }
        return list;
    }

    public long AddDebt(DebtItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
            throw new ArgumentException("กรุณากรอกชื่อหนี้");
        if (item.TotalAmount <= 0)
            throw new ArgumentException("ยอดหนี้ทั้งหมดต้องมากกว่า 0");
        if (item.RemainingAmount < 0 || item.RemainingAmount > item.TotalAmount)
            throw new ArgumentException("ยอดคงเหลือต้องอยู่ระหว่าง 0 ถึงยอดหนี้ทั้งหมด");

        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        var status = item.RemainingAmount <= 0 ? "paid" : "active";

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO debts (name, creditor, debt_type, total_amount_satang, remaining_satang,
                               monthly_payment_satang, interest_rate, due_day, next_due_date, status, note, created_at, updated_at)
            VALUES ($name, $creditor, $debtType, $total, $remaining,
                    $monthly, $interest, $dueDay, $nextDue, $status, $note, $created, $updated);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$name", item.Name.Trim());
        cmd.Parameters.AddWithValue("$creditor", item.Creditor?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("$debtType", string.IsNullOrWhiteSpace(item.DebtType) ? "เงินยืมส่วนบุคคล" : item.DebtType.Trim());
        cmd.Parameters.AddWithValue("$total", ToSatang(item.TotalAmount));
        cmd.Parameters.AddWithValue("$remaining", ToSatang(item.RemainingAmount));
        cmd.Parameters.AddWithValue("$monthly", ToSatang(Math.Max(0, item.MonthlyPayment)));
        cmd.Parameters.AddWithValue("$interest", Math.Max(0, item.InterestRate));
        cmd.Parameters.AddWithValue("$dueDay", item.DueDay.HasValue ? item.DueDay.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$nextDue", item.NextDueDate.HasValue
            ? item.NextDueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : DBNull.Value);
        cmd.Parameters.AddWithValue("$status", status);
        cmd.Parameters.AddWithValue("$note", item.Note?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("$created", now);
        cmd.Parameters.AddWithValue("$updated", now);
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    public void UpdateDebt(DebtItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
            throw new ArgumentException("กรุณากรอกชื่อหนี้");
        if (item.TotalAmount <= 0)
            throw new ArgumentException("ยอดหนี้ทั้งหมดต้องมากกว่า 0");
        if (item.RemainingAmount < 0 || item.RemainingAmount > item.TotalAmount)
            throw new ArgumentException("ยอดคงเหลือต้องอยู่ระหว่าง 0 ถึงยอดหนี้ทั้งหมด");

        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        var status = item.RemainingAmount <= 0 ? "paid" : "active";

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE debts
            SET name = $name,
                creditor = $creditor,
                debt_type = $debtType,
                total_amount_satang = $total,
                remaining_satang = $remaining,
                monthly_payment_satang = $monthly,
                interest_rate = $interest,
                due_day = $dueDay,
                next_due_date = $nextDue,
                status = $status,
                note = $note,
                updated_at = $updated
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", item.Id);
        cmd.Parameters.AddWithValue("$name", item.Name.Trim());
        cmd.Parameters.AddWithValue("$creditor", item.Creditor?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("$debtType", string.IsNullOrWhiteSpace(item.DebtType) ? "เงินยืมส่วนบุคคล" : item.DebtType.Trim());
        cmd.Parameters.AddWithValue("$total", ToSatang(item.TotalAmount));
        cmd.Parameters.AddWithValue("$remaining", ToSatang(item.RemainingAmount));
        cmd.Parameters.AddWithValue("$monthly", ToSatang(Math.Max(0, item.MonthlyPayment)));
        cmd.Parameters.AddWithValue("$interest", Math.Max(0, item.InterestRate));
        cmd.Parameters.AddWithValue("$dueDay", item.DueDay.HasValue ? item.DueDay.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$nextDue", item.NextDueDate.HasValue
            ? item.NextDueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : DBNull.Value);
        cmd.Parameters.AddWithValue("$status", status);
        cmd.Parameters.AddWithValue("$note", item.Note?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("$updated", now);
        cmd.ExecuteNonQuery();
    }

    public void DeleteDebt(long id)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM debts WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public long GetOrCreateDebtCategoryId(SqliteConnection conn, SqliteTransaction? tx = null)
    {
        using (var find = conn.CreateCommand())
        {
            find.Transaction = tx;
            find.CommandText = "SELECT id FROM categories WHERE type = 'expense' AND name = 'ผ่อนชำระ/หนี้สิน' LIMIT 1;";
            var found = find.ExecuteScalar();
            if (found != null && found != DBNull.Value) return Convert.ToInt64(found);
        }

        using (var fallback = conn.CreateCommand())
        {
            fallback.Transaction = tx;
            fallback.CommandText = "SELECT id FROM categories WHERE type = 'expense' ORDER BY sort_order ASC LIMIT 1;";
            var fb = fallback.ExecuteScalar();
            if (fb != null && fb != DBNull.Value) return Convert.ToInt64(fb);
        }

        using var insert = conn.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = """
            INSERT INTO categories (name, type, color, sort_order) VALUES ('ผ่อนชำระ/หนี้สิน', 'expense', '#A855F7', 99);
            SELECT last_insert_rowid();
            """;
        return Convert.ToInt64(insert.ExecuteScalar());
    }

    public long RecordDebtPayment(
        long debtId,
        decimal amount,
        DateTime paymentDate,
        string paymentMethod,
        string note,
        bool recordAsExpense,
        bool advanceDueDate)
    {
        if (amount <= 0)
            throw new ArgumentException("จำนวนเงินที่ชำระต้องมากกว่า 0");

        var paySatang = ToSatang(amount);
        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        var dateStr = paymentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var method = string.IsNullOrWhiteSpace(paymentMethod) ? "โอนเงิน" : paymentMethod.Trim();

        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        string debtName;
        long remainingSatang;
        int? dueDay;
        DateTime? nextDue;

        using (var get = conn.CreateCommand())
        {
            get.Transaction = tx;
            get.CommandText = "SELECT name, remaining_satang, due_day, next_due_date FROM debts WHERE id = $id;";
            get.Parameters.AddWithValue("$id", debtId);
            using var reader = get.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("ไม่พบรายการหนี้สินที่ต้องการชำระ");

            debtName = reader.GetString(0);
            remainingSatang = reader.GetInt64(1);
            dueDay = reader.IsDBNull(2) ? null : reader.GetInt32(2);
            nextDue = reader.IsDBNull(3) ? null : DateTime.ParseExact(reader.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        long? txId = null;
        if (recordAsExpense)
        {
            var catId = GetOrCreateDebtCategoryId(conn, tx);
            var txNote = string.IsNullOrWhiteSpace(note) ? $"ชำระหนี้: {debtName}" : $"ชำระหนี้: {debtName} ({note.Trim()})";
            using var insertTx = conn.CreateCommand();
            insertTx.Transaction = tx;
            insertTx.CommandText = """
                INSERT INTO transactions (type, amount_satang, category_id, payment_method, tx_date, note, created_at, updated_at)
                VALUES ('expense', $satang, $catId, $payment, $txDate, $note, $created, $updated);
                SELECT last_insert_rowid();
                """;
            insertTx.Parameters.AddWithValue("$satang", paySatang);
            insertTx.Parameters.AddWithValue("$catId", catId);
            insertTx.Parameters.AddWithValue("$payment", method);
            insertTx.Parameters.AddWithValue("$txDate", dateStr);
            insertTx.Parameters.AddWithValue("$note", txNote);
            insertTx.Parameters.AddWithValue("$created", now);
            insertTx.Parameters.AddWithValue("$updated", now);
            txId = Convert.ToInt64(insertTx.ExecuteScalar());
        }

        long paymentId;
        using (var insertPay = conn.CreateCommand())
        {
            insertPay.Transaction = tx;
            insertPay.CommandText = """
                INSERT INTO debt_payments (debt_id, transaction_id, amount_satang, payment_date, payment_method, note, created_at)
                VALUES ($debtId, $txId, $satang, $payDate, $payment, $note, $created);
                SELECT last_insert_rowid();
                """;
            insertPay.Parameters.AddWithValue("$debtId", debtId);
            insertPay.Parameters.AddWithValue("$txId", txId.HasValue ? txId.Value : DBNull.Value);
            insertPay.Parameters.AddWithValue("$satang", paySatang);
            insertPay.Parameters.AddWithValue("$payDate", dateStr);
            insertPay.Parameters.AddWithValue("$payment", method);
            insertPay.Parameters.AddWithValue("$note", note?.Trim() ?? string.Empty);
            insertPay.Parameters.AddWithValue("$created", now);
            paymentId = Convert.ToInt64(insertPay.ExecuteScalar());
        }

        long newRemaining = Math.Max(0, remainingSatang - paySatang);
        string newStatus = newRemaining == 0 ? "paid" : "active";

        DateTime? newNextDue = nextDue;
        if (newStatus == "active" && advanceDueDate && dueDay.HasValue && nextDue.HasValue)
        {
            newNextDue = FormatHelper.AdvanceNextDate(nextDue.Value, Frequencies.Monthly, dueDay);
        }

        using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            upd.CommandText = """
                UPDATE debts
                SET remaining_satang = $rem,
                    status = $status,
                    next_due_date = $nextDue,
                    updated_at = $updated
                WHERE id = $id;
                """;
            upd.Parameters.AddWithValue("$id", debtId);
            upd.Parameters.AddWithValue("$rem", newRemaining);
            upd.Parameters.AddWithValue("$status", newStatus);
            upd.Parameters.AddWithValue("$nextDue", newNextDue.HasValue
                ? newNextDue.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : DBNull.Value);
            upd.Parameters.AddWithValue("$updated", now);
            upd.ExecuteNonQuery();
        }

        tx.Commit();
        return paymentId;
    }

    public List<DebtPaymentItem> GetDebtPayments(long debtId)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, debt_id, transaction_id, amount_satang, payment_date, payment_method, note, created_at
            FROM debt_payments
            WHERE debt_id = $debtId
            ORDER BY payment_date DESC, id DESC;
            """;
        cmd.Parameters.AddWithValue("$debtId", debtId);

        var list = new List<DebtPaymentItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new DebtPaymentItem
            {
                Id = reader.GetInt64(0),
                DebtId = reader.GetInt64(1),
                TransactionId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                Amount = FromSatang(reader.GetInt64(3)),
                PaymentDate = DateTime.ParseExact(reader.GetString(4), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                PaymentMethod = reader.GetString(5),
                Note = reader.GetString(6),
                CreatedAt = DateTime.Parse(reader.GetString(7), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return list;
    }

    public void DeleteDebtPayment(long paymentId, bool alsoDeleteTransaction = true)
    {
        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        long debtId;
        long? txId;
        long paySatang;

        using (var get = conn.CreateCommand())
        {
            get.Transaction = tx;
            get.CommandText = "SELECT debt_id, transaction_id, amount_satang FROM debt_payments WHERE id = $id;";
            get.Parameters.AddWithValue("$id", paymentId);
            using var reader = get.ExecuteReader();
            if (!reader.Read()) return;
            debtId = reader.GetInt64(0);
            txId = reader.IsDBNull(1) ? null : reader.GetInt64(1);
            paySatang = reader.GetInt64(2);
        }

        using (var del = conn.CreateCommand())
        {
            del.Transaction = tx;
            del.CommandText = "DELETE FROM debt_payments WHERE id = $id;";
            del.Parameters.AddWithValue("$id", paymentId);
            del.ExecuteNonQuery();
        }

        using (var restore = conn.CreateCommand())
        {
            restore.Transaction = tx;
            restore.CommandText = """
                UPDATE debts
                SET remaining_satang = MIN(total_amount_satang, remaining_satang + $amt),
                    status = CASE WHEN MIN(total_amount_satang, remaining_satang + $amt) > 0 THEN 'active' ELSE 'paid' END,
                    updated_at = $updated
                WHERE id = $debtId;
                """;
            restore.Parameters.AddWithValue("$amt", paySatang);
            restore.Parameters.AddWithValue("$updated", now);
            restore.Parameters.AddWithValue("$debtId", debtId);
            restore.ExecuteNonQuery();
        }

        if (alsoDeleteTransaction && txId.HasValue)
        {
            using var delTx = conn.CreateCommand();
            delTx.Transaction = tx;
            delTx.CommandText = "DELETE FROM transactions WHERE id = $txId;";
            delTx.Parameters.AddWithValue("$txId", txId.Value);
            delTx.ExecuteNonQuery();
        }

        tx.Commit();
    }

    // ───────────────────────── Scheduled Income & Expenses ─────────────────────────

    public List<ScheduledItem> GetScheduledItems(bool includeInactive = false)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        var where = includeInactive ? "" : "WHERE s.is_active = 1";
        cmd.CommandText = $"""
            SELECT s.id, s.title, s.type, s.amount_satang, s.category_id,
                   c.name, c.color, s.payment_method, s.frequency, s.due_day,
                   s.next_due_date, s.is_active, s.note, s.created_at, s.updated_at
            FROM scheduled_items s
            INNER JOIN categories c ON c.id = s.category_id
            {where}
            ORDER BY s.is_active DESC, s.next_due_date ASC, s.id DESC;
            """;

        var list = new List<ScheduledItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new ScheduledItem
            {
                Id = reader.GetInt64(0),
                Title = reader.GetString(1),
                Type = reader.GetString(2),
                Amount = FromSatang(reader.GetInt64(3)),
                CategoryId = reader.GetInt64(4),
                CategoryName = reader.GetString(5),
                CategoryColor = reader.GetString(6),
                PaymentMethod = reader.GetString(7),
                Frequency = reader.GetString(8),
                DueDay = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                NextDueDate = DateTime.ParseExact(reader.GetString(10), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                IsActive = reader.GetInt32(11) == 1,
                Note = reader.GetString(12),
                CreatedAt = DateTime.Parse(reader.GetString(13), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                UpdatedAt = DateTime.Parse(reader.GetString(14), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            });
        }
        return list;
    }

    public long AddScheduledItem(ScheduledItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Title))
            throw new ArgumentException("กรุณากรอกชื่อรายการ");
        if (item.Amount <= 0)
            throw new ArgumentException("จำนวนเงินต้องมากกว่า 0");

        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO scheduled_items (title, type, amount_satang, category_id, payment_method,
                                         frequency, due_day, next_due_date, is_active, note, created_at, updated_at)
            VALUES ($title, $type, $satang, $catId, $payment,
                    $freq, $dueDay, $nextDue, $active, $note, $created, $updated);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$title", item.Title.Trim());
        cmd.Parameters.AddWithValue("$type", item.Type);
        cmd.Parameters.AddWithValue("$satang", ToSatang(item.Amount));
        cmd.Parameters.AddWithValue("$catId", item.CategoryId);
        cmd.Parameters.AddWithValue("$payment", string.IsNullOrWhiteSpace(item.PaymentMethod) ? "โอนเงิน" : item.PaymentMethod.Trim());
        cmd.Parameters.AddWithValue("$freq", item.Frequency);
        cmd.Parameters.AddWithValue("$dueDay", item.DueDay.HasValue ? item.DueDay.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$nextDue", item.NextDueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$active", item.IsActive ? 1 : 0);
        cmd.Parameters.AddWithValue("$note", item.Note?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("$created", now);
        cmd.Parameters.AddWithValue("$updated", now);
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    public void UpdateScheduledItem(ScheduledItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Title))
            throw new ArgumentException("กรุณากรอกชื่อรายการ");
        if (item.Amount <= 0)
            throw new ArgumentException("จำนวนเงินต้องมากกว่า 0");

        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE scheduled_items
            SET title = $title,
                type = $type,
                amount_satang = $satang,
                category_id = $catId,
                payment_method = $payment,
                frequency = $freq,
                due_day = $dueDay,
                next_due_date = $nextDue,
                is_active = $active,
                note = $note,
                updated_at = $updated
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", item.Id);
        cmd.Parameters.AddWithValue("$title", item.Title.Trim());
        cmd.Parameters.AddWithValue("$type", item.Type);
        cmd.Parameters.AddWithValue("$satang", ToSatang(item.Amount));
        cmd.Parameters.AddWithValue("$catId", item.CategoryId);
        cmd.Parameters.AddWithValue("$payment", string.IsNullOrWhiteSpace(item.PaymentMethod) ? "โอนเงิน" : item.PaymentMethod.Trim());
        cmd.Parameters.AddWithValue("$freq", item.Frequency);
        cmd.Parameters.AddWithValue("$dueDay", item.DueDay.HasValue ? item.DueDay.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("$nextDue", item.NextDueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$active", item.IsActive ? 1 : 0);
        cmd.Parameters.AddWithValue("$note", item.Note?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("$updated", now);
        cmd.ExecuteNonQuery();
    }

    public void DeleteScheduledItem(long id)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM scheduled_items WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public long ExecuteScheduledItem(long scheduleId, DateTime actualDate, decimal? actualAmount = null)
    {
        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        string title, type, payment, freq, note;
        long satang, catId;
        int? dueDay;
        DateTime nextDue;

        using (var get = conn.CreateCommand())
        {
            get.Transaction = tx;
            get.CommandText = """
                SELECT title, type, amount_satang, category_id, payment_method, frequency, due_day, next_due_date, note
                FROM scheduled_items WHERE id = $id;
                """;
            get.Parameters.AddWithValue("$id", scheduleId);
            using var reader = get.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("ไม่พบรายการกำหนดการ");
            title = reader.GetString(0);
            type = reader.GetString(1);
            satang = reader.GetInt64(2);
            catId = reader.GetInt64(3);
            payment = reader.GetString(4);
            freq = reader.GetString(5);
            dueDay = reader.IsDBNull(6) ? null : reader.GetInt32(6);
            nextDue = DateTime.ParseExact(reader.GetString(7), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            note = reader.GetString(8);
        }

        if (actualAmount.HasValue && actualAmount.Value > 0)
        {
            satang = ToSatang(actualAmount.Value);
        }

        var txNote = string.IsNullOrWhiteSpace(note) ? title : $"{title} — {note}";
        long txId;
        using (var insertTx = conn.CreateCommand())
        {
            insertTx.Transaction = tx;
            insertTx.CommandText = """
                INSERT INTO transactions (type, amount_satang, category_id, payment_method, tx_date, note, created_at, updated_at)
                VALUES ($type, $satang, $catId, $payment, $txDate, $note, $created, $updated);
                SELECT last_insert_rowid();
                """;
            insertTx.Parameters.AddWithValue("$type", type);
            insertTx.Parameters.AddWithValue("$satang", satang);
            insertTx.Parameters.AddWithValue("$catId", catId);
            insertTx.Parameters.AddWithValue("$payment", payment);
            insertTx.Parameters.AddWithValue("$txDate", actualDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            insertTx.Parameters.AddWithValue("$note", txNote);
            insertTx.Parameters.AddWithValue("$created", now);
            insertTx.Parameters.AddWithValue("$updated", now);
            txId = Convert.ToInt64(insertTx.ExecuteScalar());
        }

        AdvanceScheduleInternal(conn, tx, scheduleId, freq, dueDay, nextDue, now);
        tx.Commit();
        return txId;
    }

    public void SkipScheduledItem(long scheduleId)
    {
        var now = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        string freq;
        int? dueDay;
        DateTime nextDue;
        using (var get = conn.CreateCommand())
        {
            get.Transaction = tx;
            get.CommandText = "SELECT frequency, due_day, next_due_date FROM scheduled_items WHERE id = $id;";
            get.Parameters.AddWithValue("$id", scheduleId);
            using var reader = get.ExecuteReader();
            if (!reader.Read()) return;
            freq = reader.GetString(0);
            dueDay = reader.IsDBNull(1) ? null : reader.GetInt32(1);
            nextDue = DateTime.ParseExact(reader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        AdvanceScheduleInternal(conn, tx, scheduleId, freq, dueDay, nextDue, now);
        tx.Commit();
    }

    private static void AdvanceScheduleInternal(
        SqliteConnection conn, SqliteTransaction tx,
        long scheduleId, string freq, int? dueDay, DateTime nextDue, string now)
    {
        if (freq == Frequencies.Once)
        {
            using var done = conn.CreateCommand();
            done.Transaction = tx;
            done.CommandText = "UPDATE scheduled_items SET is_active = 0, updated_at = $updated WHERE id = $id;";
            done.Parameters.AddWithValue("$id", scheduleId);
            done.Parameters.AddWithValue("$updated", now);
            done.ExecuteNonQuery();
        }
        else
        {
            var newNext = FormatHelper.AdvanceNextDate(nextDue, freq, dueDay);
            using var upd = conn.CreateCommand();
            upd.Transaction = tx;
            upd.CommandText = "UPDATE scheduled_items SET next_due_date = $nextDue, updated_at = $updated WHERE id = $id;";
            upd.Parameters.AddWithValue("$id", scheduleId);
            upd.Parameters.AddWithValue("$nextDue", newNext.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            upd.Parameters.AddWithValue("$updated", now);
            upd.ExecuteNonQuery();
        }
    }

    // ───────────────────────── Unified Upcoming Timeline ─────────────────────────

    public List<UpcomingEvent> GetUpcomingEvents(int? withinDays = null)
    {
        var events = new List<UpcomingEvent>();

        foreach (var debt in GetDebts().Where(d => !d.IsPaid && d.NextDueDate.HasValue))
        {
            var due = debt.NextDueDate!.Value;
            if (withinDays.HasValue && (due.Date - DateTime.Today).Days > withinDays.Value) continue;

            var dueAmt = debt.MonthlyPayment > 0
                ? Math.Min(debt.MonthlyPayment, debt.RemainingAmount)
                : debt.RemainingAmount;

            events.Add(new UpcomingEvent
            {
                Kind = "debt",
                SourceId = debt.Id,
                Title = debt.Name,
                Subtitle = $"ชำระหนี้ • {debt.DebtType}" + (string.IsNullOrWhiteSpace(debt.Creditor) ? "" : $" ({debt.Creditor})"),
                Amount = dueAmt,
                DueDate = due,
                Color = "#8B5CF6",
                Debt = debt
            });
        }

        foreach (var s in GetScheduledItems(includeInactive: false))
        {
            if (withinDays.HasValue && (s.NextDueDate.Date - DateTime.Today).Days > withinDays.Value) continue;

            events.Add(new UpcomingEvent
            {
                Kind = s.IsIncome ? "income" : "expense",
                SourceId = s.Id,
                Title = s.Title,
                Subtitle = $"{(s.IsIncome ? "รายรับตามกำหนด" : "รายจ่ายตามกำหนด")} • {s.CategoryName} • {s.FrequencyLabel}",
                Amount = s.Amount,
                DueDate = s.NextDueDate,
                Color = s.CategoryColor,
                Schedule = s
            });
        }

        return events
            .OrderBy(e => e.DueDate.Date)
            .ThenBy(e => e.Kind == "debt" ? 0 : e.Kind == "expense" ? 1 : 2)
            .ToList();
    }
}
