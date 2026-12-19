using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using PayApp.Data;
using PayApp.Helpers;
using PayApp.Models;
using PayApp.Views;

namespace PayApp;

public partial class MainWindow : Window
{
    private readonly DatabaseService _db;
    private int _selectedYear = DateTime.Today.Year;
    private int _selectedMonth = DateTime.Today.Month;
    private int _reportYear = DateTime.Today.Year;
    private bool _isInitializing = true;

    public MainWindow()
    {
        InitializeComponent();
        _db = new DatabaseService();

        InitializeFilterCombos();
        _isInitializing = false;

        RefreshAll();
    }

    private void InitializeFilterCombos()
    {
        var payments = new List<string> { "ทุกช่องทาง" };
        payments.AddRange(PaymentMethods.All);
        FilterPaymentCombo.ItemsSource = payments;
        FilterPaymentCombo.SelectedIndex = 0;

        ReloadFilterCategories();
    }

    private void ReloadFilterCategories()
    {
        var prevSelected = (FilterCategoryCombo.SelectedItem as Category)?.Id;
        var typeTag = (FilterTypeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var cats = _db.GetCategories(string.IsNullOrEmpty(typeTag) ? null : typeTag);

        var items = new List<Category>
        {
            new() { Id = -1, Name = "ทุกหมวดหมู่" }
        };
        items.AddRange(cats);
        FilterCategoryCombo.ItemsSource = items;

        var match = prevSelected.HasValue ? items.FirstOrDefault(c => c.Id == prevSelected.Value) : null;
        FilterCategoryCombo.SelectedItem = match ?? items[0];
    }

    // ───────────────────────── Navigation & Shortcuts ─────────────────────────

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        DashboardPage.Visibility = NavDashboard.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        TransactionsPage.Visibility = NavTransactions.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PlanningPage.Visibility = NavPlanning.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        CategoriesPage.Visibility = NavCategories.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ReportsPage.Visibility = NavReports.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        RefreshAll();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.N)
        {
            e.Handled = true;
            OpenTransactionDialog(null, TxTypes.Expense);
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            e.Handled = true;
            NavTransactions.IsChecked = true;
            SearchBox.Focus();
            SearchBox.SelectAll();
        }
        else if (e.Key == Key.F5)
        {
            e.Handled = true;
            RefreshAll();
        }
    }

    private void GoToAllTransactions_Click(object sender, RoutedEventArgs e)
    {
        NavTransactions.IsChecked = true;
    }

    private void GoToPlanning_Click(object sender, RoutedEventArgs e)
    {
        NavPlanning.IsChecked = true;
    }

    // ───────────────────────── Refresh Orchestration ─────────────────────────

    private void RefreshAll()
    {
        var total = _db.GetTotalTransactionCount();
        SidebarRecordCountText.Text = $"ทั้งหมด {total:#,##0} รายการ";
        DbPathText.Text = _db.DbPath;

        // Sidebar badge for overdue or due within 7 days
        var urgentCount = _db.GetUpcomingEvents(withinDays: 7).Count;
        NavDueBadge.Visibility = urgentCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        NavDueBadgeText.Text = urgentCount > 99 ? "99+" : urgentCount.ToString();

        if (DashboardPage.Visibility == Visibility.Visible) RefreshDashboard();
        if (TransactionsPage.Visibility == Visibility.Visible) RefreshTransactions();
        if (PlanningPage.Visibility == Visibility.Visible) RefreshPlanning();
        if (CategoriesPage.Visibility == Visibility.Visible) RefreshCategories();
        if (ReportsPage.Visibility == Visibility.Visible) RefreshReports();
    }

    // ───────────────────────── Dashboard ─────────────────────────

    private void DashPrevMonth_Click(object sender, RoutedEventArgs e)
    {
        var dt = new DateTime(_selectedYear, _selectedMonth, 1).AddMonths(-1);
        _selectedYear = dt.Year;
        _selectedMonth = dt.Month;
        RefreshDashboard();
    }

    private void DashNextMonth_Click(object sender, RoutedEventArgs e)
    {
        var dt = new DateTime(_selectedYear, _selectedMonth, 1).AddMonths(1);
        _selectedYear = dt.Year;
        _selectedMonth = dt.Month;
        RefreshDashboard();
    }

    private void DashTodayMonth_Click(object sender, RoutedEventArgs e)
    {
        _selectedYear = DateTime.Today.Year;
        _selectedMonth = DateTime.Today.Month;
        RefreshDashboard();
    }

    private void DonutToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        RefreshDonut();
    }

    private void RefreshDashboard()
    {
        DashMonthLabel.Text = FormatHelper.ThaiMonthYear(_selectedYear, _selectedMonth);

        var summary = _db.GetMonthSummary(_selectedYear, _selectedMonth);
        KpiIncomeText.Text = FormatHelper.Currency(summary.TotalIncome);
        KpiIncomeDeltaText.Text = FormatHelper.PercentDelta(summary.TotalIncome, summary.PrevIncome);
        KpiIncomeCountText.Text = $" • {summary.IncomeCount} รายการ";

        KpiExpenseText.Text = FormatHelper.Currency(summary.TotalExpense);
        KpiExpenseDeltaText.Text = FormatHelper.PercentDelta(summary.TotalExpense, summary.PrevExpense);
        KpiExpenseCountText.Text = $" • {summary.ExpenseCount} รายการ";

        KpiBalanceText.Text = FormatHelper.Currency(summary.NetBalance, showSign: summary.NetBalance < 0);
        KpiBalanceText.Foreground = summary.NetBalance >= 0
            ? FormatHelper.BrushFromHex("#2563EB")
            : FormatHelper.BrushFromHex("#E11D48");
        KpiSavingsRateText.Text = summary.TotalIncome > 0
            ? $"อัตราการออม {summary.SavingsRate:0.#}% ของรายรับ"
            : "ยังไม่มีรายรับในเดือนนี้";

        var series = _db.GetMonthlySeries(_selectedYear, _selectedMonth, 6);
        DashBarChart.SetData(series);

        RefreshDonut();
        RefreshRecentTransactions();
        RefreshDashUpcoming();
    }

    private void RefreshDonut()
    {
        var type = DonutIncomeToggle.IsChecked == true ? TxTypes.Income : TxTypes.Expense;
        var title = type == TxTypes.Income ? "รวมรายรับ" : "รวมรายจ่าย";
        var slices = _db.GetCategoryBreakdown(_selectedYear, _selectedMonth, type);
        DashDonutChart.SetData(slices, title);

        DashDonutLegend.Children.Clear();
        if (slices.Count == 0)
        {
            DashDonutLegend.Children.Add(new TextBlock
            {
                Text = "ยังไม่มีรายการในเดือนนี้",
                FontSize = 12.5,
                Foreground = FormatHelper.BrushFromHex("#94A3B8"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0)
            });
            return;
        }

        foreach (var slice in slices)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });

            var dot = new Ellipse
            {
                Width = 9,
                Height = 9,
                Fill = FormatHelper.BrushFromHex(slice.Color),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(dot, 0);
            row.Children.Add(dot);

            var name = new TextBlock
            {
                Text = slice.Name,
                FontSize = 12.5,
                Foreground = FormatHelper.BrushFromHex("#334155"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(name, 1);
            row.Children.Add(name);

            var amt = new TextBlock
            {
                Text = FormatHelper.Currency(slice.Amount),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = FormatHelper.BrushFromHex("#0F172A"),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(amt, 2);
            row.Children.Add(amt);

            var pct = new TextBlock
            {
                Text = $"{slice.Percentage:0.#}%",
                FontSize = 11.5,
                Foreground = FormatHelper.BrushFromHex("#64748B"),
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(pct, 3);
            row.Children.Add(pct);

            DashDonutLegend.Children.Add(row);
        }
    }

    private void RefreshRecentTransactions()
    {
        DashRecentList.Children.Clear();
        var items = _db.GetTransactions(new TransactionFilter
        {
            Year = _selectedYear,
            Month = _selectedMonth
        }, limit: 8);

        if (items.Count == 0)
        {
            DashRecentList.Children.Add(BuildEmptyState(
                "ยังไม่มีรายการในเดือนนี้",
                "กดปุ่ม \"+ บันทึกรายรับ\" หรือ \"− บันทึกรายจ่าย\" ทางซ้ายเพื่อเริ่มบันทึก"));
            return;
        }

        foreach (var tx in items)
        {
            var rowBorder = new Border
            {
                Padding = new Thickness(12, 10, 12, 10),
                CornerRadius = new CornerRadius(10),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 0, 2)
            };
            rowBorder.MouseEnter += (_, _) => rowBorder.Background = FormatHelper.BrushFromHex("#F8FAFC");
            rowBorder.MouseLeave += (_, _) => rowBorder.Background = Brushes.Transparent;
            rowBorder.MouseLeftButtonUp += (_, _) => OpenTransactionDialog(tx);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var badge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Background = FormatHelper.SoftBrushFromHex(tx.CategoryColor, 34),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            badge.Child = new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = FormatHelper.BrushFromHex(tx.CategoryColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(badge, 0);
            grid.Children.Add(badge);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 10, 0) };
            info.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(tx.Note) ? tx.CategoryName : tx.Note,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = FormatHelper.BrushFromHex("#0F172A"),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            info.Children.Add(new TextBlock
            {
                Text = $"{tx.CategoryName} • {tx.PaymentMethod} • {FormatHelper.ThaiDate(tx.Date)}",
                FontSize = 11.5,
                Foreground = FormatHelper.BrushFromHex("#64748B")
            });
            Grid.SetColumn(info, 1);
            grid.Children.Add(info);

            var amt = new TextBlock
            {
                Text = tx.IsIncome ? FormatHelper.Currency(tx.Amount, showSign: true) : $"-{FormatHelper.Currency(tx.Amount)}",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = FormatHelper.BrushFromHex(tx.IsIncome ? "#059669" : "#E11D48"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(amt, 2);
            grid.Children.Add(amt);

            rowBorder.Child = grid;
            DashRecentList.Children.Add(rowBorder);
        }
    }

    // ───────────────────────── Transactions Page ─────────────────────────

    private void FilterType_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        ReloadFilterCategories();
        RefreshTransactions();
    }

    private void Filter_Changed(object sender, EventArgs e)
    {
        if (_isInitializing) return;
        RefreshTransactions();
    }

    private void ClearFilter_Click(object sender, RoutedEventArgs e)
    {
        _isInitializing = true;
        SearchBox.Text = string.Empty;
        FilterTypeCombo.SelectedIndex = 0;
        FilterPaymentCombo.SelectedIndex = 0;
        FilterPeriodCombo.SelectedIndex = 0;
        ReloadFilterCategories();
        _isInitializing = false;
        RefreshTransactions();
    }

    private TransactionFilter BuildCurrentFilter()
    {
        var typeTag = (FilterTypeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var cat = FilterCategoryCombo.SelectedItem as Category;
        var payment = FilterPaymentCombo.SelectedIndex > 0 ? FilterPaymentCombo.SelectedItem?.ToString() : null;
        var periodTag = (FilterPeriodCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "month";

        return new TransactionFilter
        {
            SearchText = SearchBox.Text,
            Type = string.IsNullOrEmpty(typeTag) ? null : typeTag,
            CategoryId = cat is { Id: > 0 } ? cat.Id : null,
            PaymentMethod = payment,
            Year = periodTag == "all" ? null : _selectedYear,
            Month = periodTag == "month" ? _selectedMonth : null
        };
    }

    private void RefreshTransactions()
    {
        var filter = BuildCurrentFilter();
        var items = _db.GetTransactions(filter);

        decimal inc = items.Where(x => x.IsIncome).Sum(x => x.Amount);
        decimal exp = items.Where(x => !x.IsIncome).Sum(x => x.Amount);
        decimal net = inc - exp;

        FilterCountText.Text = $"พบ {items.Count:#,##0} รายการ";
        FilterIncomeText.Text = FormatHelper.Currency(inc);
        FilterExpenseText.Text = FormatHelper.Currency(exp);
        FilterNetText.Text = FormatHelper.Currency(net, showSign: net < 0);
        FilterNetText.Foreground = net >= 0
            ? FormatHelper.BrushFromHex("#1D4ED8")
            : FormatHelper.BrushFromHex("#E11D48");

        TransactionsTableBody.Children.Clear();
        if (items.Count == 0)
        {
            TransactionsTableBody.Children.Add(BuildEmptyState(
                "ไม่พบรายการที่ตรงกับเงื่อนไข",
                "ลองเปลี่ยนตัวกรอง หรือกดปุ่ม \"+ เพิ่มรายการใหม่\" เพื่อบันทึกข้อมูล"));
            return;
        }

        foreach (var tx in items)
        {
            var border = new Border
            {
                Padding = new Thickness(18, 11, 18, 11),
                BorderBrush = FormatHelper.BrushFromHex("#F1F5F9"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Background = Brushes.White
            };
            border.MouseEnter += (_, _) => border.Background = FormatHelper.BrushFromHex("#F8FAFC");
            border.MouseLeave += (_, _) => border.Background = Brushes.White;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(135) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) });

            // Date
            var dateTb = new TextBlock
            {
                Text = FormatHelper.ThaiDate(tx.Date),
                FontSize = 13,
                Foreground = FormatHelper.BrushFromHex("#475569"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(dateTb, 0);
            grid.Children.Add(dateTb);

            // Category Pill
            var pill = new Border
            {
                Background = FormatHelper.SoftBrushFromHex(tx.CategoryColor, 30),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            var pillContent = new StackPanel { Orientation = Orientation.Horizontal };
            pillContent.Children.Add(new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = FormatHelper.BrushFromHex(tx.CategoryColor),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            pillContent.Children.Add(new TextBlock
            {
                Text = tx.CategoryName,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = FormatHelper.BrushFromHex("#0F172A"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 135
            });
            pill.Child = pillContent;
            Grid.SetColumn(pill, 1);
            grid.Children.Add(pill);

            // Note
            var noteTb = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(tx.Note) ? "—" : tx.Note,
                FontSize = 13,
                Foreground = string.IsNullOrWhiteSpace(tx.Note)
                    ? FormatHelper.BrushFromHex("#94A3B8")
                    : FormatHelper.BrushFromHex("#1E293B"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(noteTb, 2);
            grid.Children.Add(noteTb);

            // Payment
            var payTb = new TextBlock
            {
                Text = tx.PaymentMethod,
                FontSize = 12.5,
                Foreground = FormatHelper.BrushFromHex("#64748B"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(payTb, 3);
            grid.Children.Add(payTb);

            // Amount
            var amtTb = new TextBlock
            {
                Text = tx.IsIncome ? FormatHelper.Currency(tx.Amount, showSign: true) : $"-{FormatHelper.Currency(tx.Amount)}",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = FormatHelper.BrushFromHex(tx.IsIncome ? "#059669" : "#E11D48"),
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(amtTb, 4);
            grid.Children.Add(amtTb);

            // Actions
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var editBtn = new Button
            {
                Style = (Style)FindResource("IconButton"),
                ToolTip = "แก้ไข",
                Content = CreateIconPath("M3,17.25V21H6.75L17.81,9.94L14.06,6.19L3,17.25ZM20.71,7.04C21.1,6.65 21.1,6.02 20.71,5.63L18.37,3.29C17.98,2.9 17.35,2.9 16.96,3.29L15.13,5.12L18.88,8.87L20.71,7.04Z", 14)
            };
            editBtn.Click += (_, _) => OpenTransactionDialog(tx);

            var delBtn = new Button
            {
                Style = (Style)FindResource("DangerIconButton"),
                ToolTip = "ลบ",
                Margin = new Thickness(4, 0, 0, 0),
                Content = CreateIconPath("M6,19C6,20.1 6.9,21 8,21H16C17.1,21 18,20.1 18,19V7H6V19ZM19,4H15.5L14.5,3H9.5L8.5,4H5V6H19V4Z", 14)
            };
            delBtn.Click += (_, _) => DeleteTransaction(tx);

            actions.Children.Add(editBtn);
            actions.Children.Add(delBtn);
            Grid.SetColumn(actions, 5);
            grid.Children.Add(actions);

            border.Child = grid;
            TransactionsTableBody.Children.Add(border);
        }
    }

    // ───────────────────────── Transaction Actions ─────────────────────────

    private void QuickAddIncome_Click(object sender, RoutedEventArgs e) => OpenTransactionDialog(null, TxTypes.Income);
    private void QuickAddExpense_Click(object sender, RoutedEventArgs e) => OpenTransactionDialog(null, TxTypes.Expense);
    private void AddTransaction_Click(object sender, RoutedEventArgs e) => OpenTransactionDialog(null, TxTypes.Expense);

    private void OpenTransactionDialog(TransactionItem? editing, string? defaultType = null)
    {
        var defaultDate = (_selectedYear == DateTime.Today.Year && _selectedMonth == DateTime.Today.Month)
            ? DateTime.Today
            : new DateTime(_selectedYear, _selectedMonth, 1);

        var dlg = new TransactionDialog(_db, editing, defaultType, defaultDate) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.ResultItem != null)
        {
            if (editing == null)
            {
                _db.AddTransaction(dlg.ResultItem);
                // Jump dashboard month to the added item's month so user sees it immediately
                _selectedYear = dlg.ResultItem.Date.Year;
                _selectedMonth = dlg.ResultItem.Date.Month;
            }
            else
            {
                _db.UpdateTransaction(dlg.ResultItem);
            }
            RefreshAll();
        }
    }

    private void DeleteTransaction(TransactionItem tx)
    {
        var label = string.IsNullOrWhiteSpace(tx.Note) ? tx.CategoryName : tx.Note;
        var res = MessageBox.Show(
            $"ต้องการลบรายการ \"{label}\" ({FormatHelper.Currency(tx.Amount)}) หรือไม่?",
            "ยืนยันการลบรายการ",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (res == MessageBoxResult.Yes)
        {
            _db.DeleteTransaction(tx.Id);
            RefreshAll();
        }
    }

    // ───────────────────────── Planning: Debts & Schedules ─────────────────────────

    private void RefreshDashUpcoming()
    {
        var activeDebts = _db.GetDebts().Where(d => !d.IsPaid).ToList();
        var totalDebt = activeDebts.Sum(d => d.RemainingAmount);
        DashDebtSummaryText.Text = totalDebt > 0
            ? $"หนี้คงเหลือรวม {FormatHelper.Currency(totalDebt)} ({activeDebts.Count} รายการ)"
            : "ไม่มีหนี้คงค้าง";

        DashUpcomingList.Children.Clear();
        var upcoming = _db.GetUpcomingEvents(withinDays: 30).Take(6).ToList();
        if (upcoming.Count == 0)
        {
            DashUpcomingList.Children.Add(BuildEmptyState(
                "ไม่มีกำหนดการใน 30 วันข้างหน้า",
                "เพิ่มหนี้หรือกำหนดการรับ-จ่ายเพื่อติดตามล่วงหน้า"));
            return;
        }

        foreach (var ev in upcoming)
        {
            DashUpcomingList.Children.Add(BuildCompactUpcomingRow(ev));
        }
    }

    private FrameworkElement BuildCompactUpcomingRow(UpcomingEvent ev)
    {
        var border = new Border
        {
            Padding = new Thickness(10, 9, 10, 9),
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(0, 0, 0, 4),
            Background = FormatHelper.BrushFromHex("#F8FAFC")
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var (badgeText, badgeFg, badgeBg) = FormatHelper.DueCountdownBadge(ev.DueDate);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new Ellipse
        {
            Width = 7,
            Height = 7,
            Fill = FormatHelper.BrushFromHex(ev.Kind == "income" ? "#10B981" : ev.Kind == "debt" ? "#7C3AED" : "#F43F5E"),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        titleRow.Children.Add(new TextBlock
        {
            Text = ev.Title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = FormatHelper.BrushFromHex("#0F172A"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 175
        });
        info.Children.Add(titleRow);

        var metaRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(13, 2, 0, 0) };
        metaRow.Children.Add(new TextBlock
        {
            Text = FormatHelper.ThaiDate(ev.DueDate),
            FontSize = 11.2,
            Foreground = FormatHelper.BrushFromHex("#64748B"),
            Margin = new Thickness(0, 0, 6, 0)
        });
        var pill = new Border
        {
            Background = FormatHelper.BrushFromHex(badgeBg),
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(6, 1, 6, 1)
        };
        pill.Child = new TextBlock
        {
            Text = badgeText,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = FormatHelper.BrushFromHex(badgeFg)
        };
        metaRow.Children.Add(pill);
        info.Children.Add(metaRow);

        Grid.SetColumn(info, 0);
        grid.Children.Add(info);

        var amt = new TextBlock
        {
            Text = ev.Kind == "income" ? FormatHelper.Currency(ev.Amount, showSign: true) : FormatHelper.Currency(ev.Amount),
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = FormatHelper.BrushFromHex(ev.Kind == "income" ? "#059669" : ev.Kind == "debt" ? "#7C3AED" : "#E11D48"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(amt, 1);
        grid.Children.Add(amt);

        var actionBtn = new Button
        {
            Content = ev.Kind == "income" ? "รับ" : "จ่าย",
            Style = (Style)FindResource(ev.Kind == "income" ? "IncomeButton" : ev.Kind == "debt" ? "PrimaryButton" : "ExpenseButton"),
            Padding = new Thickness(10, 4, 10, 4),
            FontSize = 11.5,
            VerticalAlignment = VerticalAlignment.Center
        };
        actionBtn.Click += (_, _) => ExecuteUpcomingEvent(ev);
        Grid.SetColumn(actionBtn, 2);
        grid.Children.Add(actionBtn);

        border.Child = grid;
        return border;
    }

    private void PlanTab_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        TimelineSection.Visibility = TabTimeline.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DebtsSection.Visibility = TabDebts.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SchedulesSection.Visibility = TabSchedules.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshPlanning()
    {
        var debts = _db.GetDebts();
        var activeDebts = debts.Where(d => !d.IsPaid).ToList();
        var totalDebtRemaining = activeDebts.Sum(d => d.RemainingAmount);
        PlanDebtTotalText.Text = FormatHelper.Currency(totalDebtRemaining);
        PlanDebtCountText.Text = $"{activeDebts.Count} รายการที่ยังต้องชำระ";

        var upcoming30 = _db.GetUpcomingEvents(withinDays: 30);
        var incEvents = upcoming30.Where(e => e.Kind == "income").ToList();
        var outEvents = upcoming30.Where(e => e.Kind != "income").ToList();

        PlanUpcomingIncomeText.Text = FormatHelper.Currency(incEvents.Sum(e => e.Amount));
        PlanUpcomingIncomeCountText.Text = $"{incEvents.Count} กำหนดการ";
        PlanUpcomingOutText.Text = FormatHelper.Currency(outEvents.Sum(e => e.Amount));
        PlanUpcomingOutCountText.Text = $"{outEvents.Count} รายการ (หนี้ + รายจ่าย)";

        RefreshTimeline();
        RefreshDebtsList(debts);
        RefreshSchedulesList();
    }

    private void RefreshTimeline()
    {
        TimelineListPanel.Children.Clear();
        var events = _db.GetUpcomingEvents(withinDays: null);
        if (events.Count == 0)
        {
            TimelineListPanel.Children.Add(BuildEmptyState(
                "ยังไม่มีกำหนดการใดๆ",
                "กดปุ่ม \"+ เพิ่มหนี้สิน\" หรือ \"+ เพิ่มกำหนดการรับ-จ่าย\" ด้านบนเพื่อเริ่มต้นวางแผนการเงิน"));
            return;
        }

        foreach (var ev in events)
        {
            var (badgeText, badgeFg, badgeBg) = FormatHelper.DueCountdownBadge(ev.DueDate);
            var row = new Border
            {
                Padding = new Thickness(14, 12, 14, 12),
                CornerRadius = new CornerRadius(11),
                BorderBrush = FormatHelper.BrushFromHex("#F1F5F9"),
                BorderThickness = new Thickness(1),
                Background = Brushes.White,
                Margin = new Thickness(0, 0, 0, 8)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Date
            var datePanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            datePanel.Children.Add(new TextBlock
            {
                Text = FormatHelper.ThaiDate(ev.DueDate),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = FormatHelper.BrushFromHex("#0F172A")
            });
            Grid.SetColumn(datePanel, 0);
            grid.Children.Add(datePanel);

            // Title & Subtitle
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            var kindColor = ev.Kind == "income" ? "#10B981" : ev.Kind == "debt" ? "#7C3AED" : "#F43F5E";
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = FormatHelper.BrushFromHex(kindColor), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            titleRow.Children.Add(new TextBlock { Text = ev.Title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = FormatHelper.BrushFromHex("#0F172A") });
            info.Children.Add(titleRow);
            info.Children.Add(new TextBlock
            {
                Text = ev.Subtitle,
                FontSize = 11.8,
                Foreground = FormatHelper.BrushFromHex("#64748B"),
                Margin = new Thickness(15, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(info, 1);
            grid.Children.Add(info);

            // Countdown Badge
            var badge = new Border
            {
                Background = FormatHelper.BrushFromHex(badgeBg),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Child = new TextBlock
            {
                Text = badgeText,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = FormatHelper.BrushFromHex(badgeFg)
            };
            Grid.SetColumn(badge, 2);
            grid.Children.Add(badge);

            // Amount
            var amt = new TextBlock
            {
                Text = ev.Kind == "income" ? FormatHelper.Currency(ev.Amount, showSign: true) : $"-{FormatHelper.Currency(ev.Amount)}",
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = FormatHelper.BrushFromHex(ev.Kind == "income" ? "#059669" : ev.Kind == "debt" ? "#7C3AED" : "#E11D48"),
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            };
            Grid.SetColumn(amt, 3);
            grid.Children.Add(amt);

            // Action
            var btn = new Button
            {
                Content = ev.Kind == "income" ? "รับเงินแล้ว" : ev.Kind == "debt" ? "จ่ายหนี้" : "จ่ายแล้ว",
                Style = (Style)FindResource(ev.Kind == "income" ? "IncomeButton" : ev.Kind == "debt" ? "PrimaryButton" : "ExpenseButton"),
                Padding = new Thickness(13, 6, 13, 6),
                FontSize = 12.2,
                MinWidth = 88,
                VerticalAlignment = VerticalAlignment.Center
            };
            btn.Click += (_, _) => ExecuteUpcomingEvent(ev);
            Grid.SetColumn(btn, 4);
            grid.Children.Add(btn);

            row.Child = grid;
            TimelineListPanel.Children.Add(row);
        }
    }

    private void RefreshDebtsList(List<DebtItem> debts)
    {
        DebtsSection.Children.Clear();
        if (debts.Count == 0)
        {
            var emptyCard = new Border { Style = (Style)FindResource("CardStyle"), Padding = new Thickness(20) };
            emptyCard.Child = BuildEmptyState(
                "ยังไม่มีรายการหนี้สิน",
                "กดปุ่ม \"+ เพิ่มหนี้สิน\" ด้านบนเพื่อบันทึกบัตรเครดิต ผ่อนสินค้า หรือเงินยืม");
            DebtsSection.Children.Add(emptyCard);
            return;
        }

        foreach (var debt in debts)
        {
            var card = new Border
            {
                Style = (Style)FindResource("CardStyle"),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 0, 14),
                Opacity = debt.IsPaid ? 0.78 : 1.0
            };

            var stack = new StackPanel();

            // Header row
            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel();
            var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
            nameRow.Children.Add(new TextBlock
            {
                Text = debt.Name,
                FontSize = 16.5,
                FontWeight = FontWeights.Bold,
                Foreground = FormatHelper.BrushFromHex("#0F172A"),
                VerticalAlignment = VerticalAlignment.Center
            });
            var typeTag = new Border
            {
                Background = FormatHelper.BrushFromHex("#F5F3FF"),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(9, 2, 9, 2),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            typeTag.Child = new TextBlock { Text = debt.DebtType, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = FormatHelper.BrushFromHex("#6D28D9") };
            nameRow.Children.Add(typeTag);

            if (debt.IsPaid)
            {
                var paidTag = new Border
                {
                    Background = FormatHelper.BrushFromHex("#ECFDF5"),
                    CornerRadius = new CornerRadius(999),
                    Padding = new Thickness(9, 2, 9, 2),
                    Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                paidTag.Child = new TextBlock { Text = "✓ ชำระครบแล้ว", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = FormatHelper.BrushFromHex("#059669") };
                nameRow.Children.Add(paidTag);
            }
            else if (debt.NextDueDate.HasValue)
            {
                var (bt, bfg, bbg) = FormatHelper.DueCountdownBadge(debt.NextDueDate.Value);
                var dueTag = new Border
                {
                    Background = FormatHelper.BrushFromHex(bbg),
                    CornerRadius = new CornerRadius(999),
                    Padding = new Thickness(9, 2, 9, 2),
                    Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                dueTag.Child = new TextBlock { Text = $"{bt} ({FormatHelper.ThaiDate(debt.NextDueDate.Value)})", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = FormatHelper.BrushFromHex(bfg) };
                nameRow.Children.Add(dueTag);
            }

            titleStack.Children.Add(nameRow);

            var subParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(debt.Creditor)) subParts.Add($"เจ้าหนี้: {debt.Creditor}");
            if (debt.MonthlyPayment > 0) subParts.Add($"ค่างวด: {FormatHelper.Currency(debt.MonthlyPayment)}/เดือน");
            if (debt.DueDay.HasValue) subParts.Add($"ครบกำหนดทุกวันที่ {debt.DueDay.Value}");
            if (debt.InterestRate > 0) subParts.Add($"ดอกเบี้ย {debt.InterestRate:0.##}%/ปี");
            if (!string.IsNullOrWhiteSpace(debt.Note)) subParts.Add(debt.Note);

            if (subParts.Count > 0)
            {
                titleStack.Children.Add(new TextBlock
                {
                    Text = string.Join(" • ", subParts),
                    FontSize = 12.2,
                    Foreground = FormatHelper.BrushFromHex("#64748B"),
                    Margin = new Thickness(0, 4, 0, 0)
                });
            }
            Grid.SetColumn(titleStack, 0);
            topGrid.Children.Add(titleStack);

            // Buttons
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!debt.IsPaid)
            {
                var payBtn = new Button
                {
                    Content = "จ่ายหนี้",
                    Style = (Style)FindResource("PrimaryButton"),
                    Padding = new Thickness(14, 6, 14, 6),
                    FontSize = 12.5,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                payBtn.Click += (_, _) => OpenDebtPaymentDialog(debt);
                btnRow.Children.Add(payBtn);
            }

            var histBtn = new Button
            {
                Content = $"ประวัติ ({debt.PaymentCount})",
                Style = (Style)FindResource("SecondaryButton"),
                Padding = new Thickness(11, 6, 11, 6),
                FontSize = 12,
                Margin = new Thickness(0, 0, 6, 0)
            };
            histBtn.Click += (_, _) => OpenDebtHistoryDialog(debt);
            btnRow.Children.Add(histBtn);

            var editBtn = new Button
            {
                Style = (Style)FindResource("IconButton"),
                ToolTip = "แก้ไขหนี้สิน",
                Content = CreateIconPath("M3,17.25V21H6.75L17.81,9.94L14.06,6.19L3,17.25ZM20.71,7.04C21.1,6.65 21.1,6.02 20.71,5.63L18.37,3.29C17.98,2.9 17.35,2.9 16.96,3.29L15.13,5.12L18.88,8.87L20.71,7.04Z", 14)
            };
            editBtn.Click += (_, _) => OpenDebtDialog(debt);
            btnRow.Children.Add(editBtn);

            var delBtn = new Button
            {
                Style = (Style)FindResource("DangerIconButton"),
                ToolTip = "ลบหนี้สิน",
                Margin = new Thickness(2, 0, 0, 0),
                Content = CreateIconPath("M6,19C6,20.1 6.9,21 8,21H16C17.1,21 18,20.1 18,19V7H6V19ZM19,4H15.5L14.5,3H9.5L8.5,4H5V6H19V4Z", 14)
            };
            delBtn.Click += (_, _) => DeleteDebt(debt);
            btnRow.Children.Add(delBtn);

            Grid.SetColumn(btnRow, 1);
            topGrid.Children.Add(btnRow);
            stack.Children.Add(topGrid);

            // Progress bar & numbers
            var progressBg = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = debt.PaidPercent,
                Height = 8,
                Margin = new Thickness(0, 14, 0, 6),
                Foreground = FormatHelper.BrushFromHex(debt.IsPaid ? "#10B981" : "#7C3AED"),
                Background = FormatHelper.BrushFromHex("#E2E8F0"),
                BorderThickness = new Thickness(0)
            };
            stack.Children.Add(progressBg);

            var numGrid = new Grid();
            numGrid.Children.Add(new TextBlock
            {
                Text = $"ชำระแล้ว {FormatHelper.Currency(debt.PaidAmount)} จาก {FormatHelper.Currency(debt.TotalAmount)} ({debt.PaidPercent:0.#}%)",
                FontSize = 12,
                Foreground = FormatHelper.BrushFromHex("#64748B"),
                HorizontalAlignment = HorizontalAlignment.Left
            });
            numGrid.Children.Add(new TextBlock
            {
                Text = $"คงเหลือ {FormatHelper.Currency(debt.RemainingAmount)}",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = FormatHelper.BrushFromHex(debt.IsPaid ? "#059669" : "#7C3AED"),
                HorizontalAlignment = HorizontalAlignment.Right
            });
            stack.Children.Add(numGrid);

            card.Child = stack;
            DebtsSection.Children.Add(card);
        }
    }

    private void RefreshSchedulesList()
    {
        var all = _db.GetScheduledItems(includeInactive: true);
        PopulateSchedulePanel(ScheduledIncomeListPanel, all.Where(s => s.IsIncome).ToList());
        PopulateSchedulePanel(ScheduledExpenseListPanel, all.Where(s => !s.IsIncome).ToList());
    }

    private void PopulateSchedulePanel(StackPanel panel, List<ScheduledItem> items)
    {
        panel.Children.Clear();
        if (items.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "ยังไม่มีกำหนดการ",
                FontSize = 13,
                Foreground = FormatHelper.BrushFromHex("#94A3B8"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 20, 0, 20)
            });
            return;
        }

        foreach (var item in items)
        {
            var border = new Border
            {
                BorderBrush = FormatHelper.BrushFromHex("#F1F5F9"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(4, 11, 4, 11),
                Opacity = item.IsActive ? 1.0 : 0.55
            };

            var stack = new StackPanel();
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel();
            info.Children.Add(new TextBlock
            {
                Text = item.Title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = FormatHelper.BrushFromHex("#0F172A")
            });
            info.Children.Add(new TextBlock
            {
                Text = $"{item.CategoryName} • {item.FrequencyLabel} • {item.PaymentMethod}",
                FontSize = 11.8,
                Foreground = FormatHelper.BrushFromHex("#64748B"),
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(info, 0);
            top.Children.Add(info);

            var amt = new TextBlock
            {
                Text = item.IsIncome ? FormatHelper.Currency(item.Amount, showSign: true) : FormatHelper.Currency(item.Amount),
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = FormatHelper.BrushFromHex(item.IsIncome ? "#059669" : "#E11D48"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(amt, 1);
            top.Children.Add(amt);
            stack.Children.Add(top);

            var bottom = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            var leftMeta = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (item.IsActive)
            {
                var (bt, bfg, bbg) = FormatHelper.DueCountdownBadge(item.NextDueDate);
                var pill = new Border
                {
                    Background = FormatHelper.BrushFromHex(bbg),
                    CornerRadius = new CornerRadius(999),
                    Padding = new Thickness(8, 2, 8, 2),
                    Margin = new Thickness(0, 0, 8, 0)
                };
                pill.Child = new TextBlock { Text = $"{bt} • {FormatHelper.ThaiDate(item.NextDueDate)}", FontSize = 11.2, FontWeight = FontWeights.SemiBold, Foreground = FormatHelper.BrushFromHex(bfg) };
                leftMeta.Children.Add(pill);
            }
            else
            {
                leftMeta.Children.Add(new TextBlock { Text = "เสร็จสิ้นแล้ว (ครั้งเดียว)", FontSize = 11.5, Foreground = FormatHelper.BrushFromHex("#64748B") });
            }
            bottom.Children.Add(leftMeta);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            if (item.IsActive)
            {
                var runBtn = new Button
                {
                    Content = item.IsIncome ? "รับแล้ว" : "จ่ายแล้ว",
                    Style = (Style)FindResource(item.IsIncome ? "IncomeButton" : "ExpenseButton"),
                    Padding = new Thickness(10, 4, 10, 4),
                    FontSize = 11.5,
                    Margin = new Thickness(0, 0, 5, 0)
                };
                runBtn.Click += (_, _) => ExecuteScheduledItemAction(item);
                actions.Children.Add(runBtn);

                if (item.Frequency != Frequencies.Once)
                {
                    var skipBtn = new Button
                    {
                        Content = "ข้ามรอบ",
                        Style = (Style)FindResource("SecondaryButton"),
                        Padding = new Thickness(8, 4, 8, 4),
                        FontSize = 11.5,
                        Margin = new Thickness(0, 0, 4, 0)
                    };
                    skipBtn.Click += (_, _) =>
                    {
                        _db.SkipScheduledItem(item.Id);
                        RefreshAll();
                    };
                    actions.Children.Add(skipBtn);
                }
            }

            var editBtn = new Button
            {
                Style = (Style)FindResource("IconButton"),
                ToolTip = "แก้ไข",
                Content = CreateIconPath("M3,17.25V21H6.75L17.81,9.94L14.06,6.19L3,17.25ZM20.71,7.04C21.1,6.65 21.1,6.02 20.71,5.63L18.37,3.29C17.98,2.9 17.35,2.9 16.96,3.29L15.13,5.12L18.88,8.87L20.71,7.04Z", 13)
            };
            editBtn.Click += (_, _) => OpenScheduledDialog(item);
            actions.Children.Add(editBtn);

            var delBtn = new Button
            {
                Style = (Style)FindResource("DangerIconButton"),
                ToolTip = "ลบ",
                Margin = new Thickness(2, 0, 0, 0),
                Content = CreateIconPath("M6,19C6,20.1 6.9,21 8,21H16C17.1,21 18,20.1 18,19V7H6V19ZM19,4H15.5L14.5,3H9.5L8.5,4H5V6H19V4Z", 13)
            };
            delBtn.Click += (_, _) => DeleteScheduledItem(item);
            actions.Children.Add(delBtn);

            bottom.Children.Add(actions);
            stack.Children.Add(bottom);

            border.Child = stack;
            panel.Children.Add(border);
        }
    }

    private void AddDebt_Click(object sender, RoutedEventArgs e) => OpenDebtDialog(null);
    private void AddScheduled_Click(object sender, RoutedEventArgs e) => OpenScheduledDialog(null);
    private void AddScheduledIncome_Click(object sender, RoutedEventArgs e) => OpenScheduledDialog(null, TxTypes.Income);
    private void AddScheduledExpense_Click(object sender, RoutedEventArgs e) => OpenScheduledDialog(null, TxTypes.Expense);

    private void OpenDebtDialog(DebtItem? editing)
    {
        var dlg = new DebtDialog(editing) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.ResultItem != null)
        {
            if (editing == null) _db.AddDebt(dlg.ResultItem);
            else _db.UpdateDebt(dlg.ResultItem);
            RefreshAll();
        }
    }

    private void OpenDebtPaymentDialog(DebtItem debt)
    {
        var dlg = new DebtPaymentDialog(debt) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _db.RecordDebtPayment(
                debt.Id,
                dlg.PaidAmount,
                dlg.PaymentDate,
                dlg.PaymentMethod,
                dlg.Note,
                dlg.RecordAsExpense,
                dlg.AdvanceDueDate);
            RefreshAll();
        }
    }

    private void OpenDebtHistoryDialog(DebtItem debt)
    {
        var dlg = new DebtHistoryDialog(_db, debt.Id) { Owner = this };
        dlg.ShowDialog();
        if (dlg.Changed) RefreshAll();
    }

    private void DeleteDebt(DebtItem debt)
    {
        var res = MessageBox.Show(
            $"ต้องการลบรายการหนี้ \"{debt.Name}\" และประวัติการชำระทั้งหมดหรือไม่?\n(รายการรายจ่ายที่เคยบันทึกไว้ในบัญชีหลักจะยังคงอยู่)",
            "ยืนยันการลบหนี้สิน",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (res == MessageBoxResult.Yes)
        {
            _db.DeleteDebt(debt.Id);
            RefreshAll();
        }
    }

    private void OpenScheduledDialog(ScheduledItem? editing, string? defaultType = null)
    {
        var dlg = new ScheduledDialog(_db, editing, defaultType) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.ResultItem != null)
        {
            if (editing == null) _db.AddScheduledItem(dlg.ResultItem);
            else _db.UpdateScheduledItem(dlg.ResultItem);
            RefreshAll();
        }
    }

    private void ExecuteScheduledItemAction(ScheduledItem item)
    {
        var actionWord = item.IsIncome ? "รับเงิน" : "จ่ายเงิน";
        var res = MessageBox.Show(
            $"ยืนยันการบันทึก{actionWord} \"{item.Title}\" จำนวน {FormatHelper.Currency(item.Amount)} ณ วันนี้หรือไม่?\n" +
            (item.Frequency == Frequencies.Once
                ? "(กำหนดการครั้งเดียวนี้จะถูกทำเครื่องหมายว่าเสร็จสิ้น)"
                : "(ระบบจะเลื่อนวันครบกำหนดไปยังรอบถัดไปให้อัตโนมัติ)"),
            $"ยืนยันบันทึก{actionWord}",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (res == MessageBoxResult.Yes)
        {
            _db.ExecuteScheduledItem(item.Id, DateTime.Today);
            RefreshAll();
        }
    }

    private void DeleteScheduledItem(ScheduledItem item)
    {
        var res = MessageBox.Show(
            $"ต้องการลบกำหนดการ \"{item.Title}\" หรือไม่?",
            "ยืนยันการลบกำหนดการ",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (res == MessageBoxResult.Yes)
        {
            _db.DeleteScheduledItem(item.Id);
            RefreshAll();
        }
    }

    private void ExecuteUpcomingEvent(UpcomingEvent ev)
    {
        if (ev.Kind == "debt" && ev.Debt != null)
        {
            OpenDebtPaymentDialog(ev.Debt);
        }
        else if (ev.Schedule != null)
        {
            ExecuteScheduledItemAction(ev.Schedule);
        }
    }

    // ───────────────────────── Categories Page ─────────────────────────

    private void RefreshCategories()
    {
        var incomeCats = _db.GetCategories(TxTypes.Income);
        var expenseCats = _db.GetCategories(TxTypes.Expense);

        PopulateCategoryList(IncomeCategoriesPanel, incomeCats);
        PopulateCategoryList(ExpenseCategoriesPanel, expenseCats);
    }

    private void PopulateCategoryList(StackPanel panel, List<Category> categories)
    {
        panel.Children.Clear();
        if (categories.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "ยังไม่มีหมวดหมู่",
                FontSize = 13,
                Foreground = FormatHelper.BrushFromHex("#94A3B8"),
                Margin = new Thickness(0, 12, 0, 12)
            });
            return;
        }

        foreach (var cat in categories)
        {
            var row = new Border
            {
                BorderBrush = FormatHelper.BrushFromHex("#F1F5F9"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(6, 10, 4, 10)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var swatch = new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(5),
                Background = FormatHelper.BrushFromHex(cat.Color),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(swatch, 0);
            grid.Children.Add(swatch);

            var nameTb = new TextBlock
            {
                Text = cat.Name,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                Foreground = FormatHelper.BrushFromHex("#0F172A"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(nameTb, 1);
            grid.Children.Add(nameTb);

            var countBadge = new Border
            {
                Background = FormatHelper.BrushFromHex("#F1F5F9"),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(9, 2, 9, 2),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            countBadge.Child = new TextBlock
            {
                Text = $"{cat.UsageCount} รายการ",
                FontSize = 11.5,
                Foreground = FormatHelper.BrushFromHex("#64748B")
            };
            Grid.SetColumn(countBadge, 2);
            grid.Children.Add(countBadge);

            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            var editBtn = new Button
            {
                Style = (Style)FindResource("IconButton"),
                ToolTip = "แก้ไขหมวดหมู่",
                Content = CreateIconPath("M3,17.25V21H6.75L17.81,9.94L14.06,6.19L3,17.25ZM20.71,7.04C21.1,6.65 21.1,6.02 20.71,5.63L18.37,3.29C17.98,2.9 17.35,2.9 16.96,3.29L15.13,5.12L18.88,8.87L20.71,7.04Z", 13)
            };
            editBtn.Click += (_, _) => EditCategory(cat);

            var delBtn = new Button
            {
                Style = (Style)FindResource("DangerIconButton"),
                ToolTip = "ลบหมวดหมู่",
                Margin = new Thickness(2, 0, 0, 0),
                Content = CreateIconPath("M6,19C6,20.1 6.9,21 8,21H16C17.1,21 18,20.1 18,19V7H6V19ZM19,4H15.5L14.5,3H9.5L8.5,4H5V6H19V4Z", 13)
            };
            delBtn.Click += (_, _) => DeleteCategory(cat);

            actions.Children.Add(editBtn);
            actions.Children.Add(delBtn);
            Grid.SetColumn(actions, 3);
            grid.Children.Add(actions);

            row.Child = grid;
            panel.Children.Add(row);
        }
    }

    private void AddIncomeCategory_Click(object sender, RoutedEventArgs e) => AddCategory(TxTypes.Income);
    private void AddExpenseCategory_Click(object sender, RoutedEventArgs e) => AddCategory(TxTypes.Expense);

    private void AddCategory(string type)
    {
        var dlg = new CategoryDialog(type) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                _db.AddCategory(dlg.CategoryName, type, dlg.SelectedColor);
                ReloadFilterCategories();
                RefreshAll();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ไม่สามารถเพิ่มหมวดหมู่ได้ (อาจมีชื่อซ้ำ):\n{ex.Message}", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void EditCategory(Category cat)
    {
        var dlg = new CategoryDialog(cat.Type, cat) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                _db.UpdateCategory(cat.Id, dlg.CategoryName, dlg.SelectedColor);
                ReloadFilterCategories();
                RefreshAll();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ไม่สามารถแก้ไขหมวดหมู่ได้:\n{ex.Message}", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void DeleteCategory(Category cat)
    {
        if (cat.UsageCount > 0)
        {
            MessageBox.Show(
                $"ไม่สามารถลบหมวดหมู่ \"{cat.Name}\" ได้ เนื่องจากมีรายการที่ใช้งานอยู่ {cat.UsageCount} รายการ\nกรุณาย้ายหรือลบรายการเหล่านั้นก่อน",
                "ไม่สามารถลบได้",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var res = MessageBox.Show(
            $"ต้องการลบหมวดหมู่ \"{cat.Name}\" หรือไม่?",
            "ยืนยันการลบหมวดหมู่",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (res == MessageBoxResult.Yes)
        {
            try
            {
                _db.DeleteCategory(cat.Id);
                ReloadFilterCategories();
                RefreshAll();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    // ───────────────────────── Reports & Backup Page ─────────────────────────

    private void ReportPrevYear_Click(object sender, RoutedEventArgs e)
    {
        _reportYear--;
        RefreshReports();
    }

    private void ReportNextYear_Click(object sender, RoutedEventArgs e)
    {
        _reportYear++;
        RefreshReports();
    }

    private void RefreshReports()
    {
        ReportYearLabel.Text = $"ปี พ.ศ. {_reportYear + 543}";
        var series = _db.GetYearlySeries(_reportYear);

        decimal yearInc = series.Sum(s => s.Income);
        decimal yearExp = series.Sum(s => s.Expense);
        decimal yearNet = yearInc - yearExp;

        YearIncomeText.Text = FormatHelper.Currency(yearInc);
        YearExpenseText.Text = FormatHelper.Currency(yearExp);
        YearNetText.Text = FormatHelper.Currency(yearNet, showSign: yearNet < 0);
        YearNetText.Foreground = yearNet >= 0
            ? FormatHelper.BrushFromHex("#2563EB")
            : FormatHelper.BrushFromHex("#E11D48");

        ReportBarChart.SetData(series);

        ReportMonthRowsPanel.Children.Clear();
        foreach (var m in series)
        {
            var row = new Border
            {
                Padding = new Thickness(16, 9, 16, 9),
                BorderBrush = FormatHelper.BrushFromHex("#F1F5F9"),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(115) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(115) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(115) });

            grid.Children.Add(MakeCell(FormatHelper.ThaiMonthFull(m.Month), "#1E293B", 0, TextAlignment.Left, false));
            grid.Children.Add(MakeCell(m.Income > 0 ? FormatHelper.Currency(m.Income) : "—", m.Income > 0 ? "#059669" : "#CBD5E1", 1, TextAlignment.Right, m.Income > 0));
            grid.Children.Add(MakeCell(m.Expense > 0 ? FormatHelper.Currency(m.Expense) : "—", m.Expense > 0 ? "#E11D48" : "#CBD5E1", 2, TextAlignment.Right, m.Expense > 0));
            grid.Children.Add(MakeCell(
                m.Income == 0 && m.Expense == 0 ? "—" : FormatHelper.Currency(m.Net, showSign: m.Net < 0),
                m.Net > 0 ? "#2563EB" : m.Net < 0 ? "#E11D48" : "#CBD5E1",
                3, TextAlignment.Right, m.Income > 0 || m.Expense > 0));

            row.Child = grid;
            ReportMonthRowsPanel.Children.Add(row);
        }
    }

    private static TextBlock MakeCell(string text, string color, int col, TextAlignment align, bool bold)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 12.8,
            Foreground = FormatHelper.BrushFromHex(color),
            TextAlignment = align,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(tb, col);
        return tb;
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        DoExportCsv(BuildCurrentFilter(), $"payapp-filtered-{DateTime.Now:yyyyMMdd}.csv");
    }

    private void ExportAllCsv_Click(object sender, RoutedEventArgs e)
    {
        DoExportCsv(null, $"payapp-all-{DateTime.Now:yyyyMMdd}.csv");
    }

    private void DoExportCsv(TransactionFilter? filter, string defaultFileName)
    {
        var dlg = new SaveFileDialog
        {
            Title = "ส่งออกข้อมูลเป็น CSV",
            Filter = "CSV File (*.csv)|*.csv",
            FileName = defaultFileName
        };
        if (dlg.ShowDialog() == true)
        {
            var count = _db.ExportToCsv(dlg.FileName, filter);
            MessageBox.Show(
                $"ส่งออกข้อมูลสำเร็จ {count:#,##0} รายการ\nตำแหน่งไฟล์: {dlg.FileName}",
                "ส่งออก CSV สำเร็จ",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void BackupDb_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "สำรองฐานข้อมูล SQLite",
            Filter = "SQLite Database (*.db)|*.db",
            FileName = $"payapp-backup-{DateTime.Now:yyyyMMdd-HHmm}.db"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                _db.BackupDatabase(dlg.FileName);
                MessageBox.Show(
                    $"สำรองฐานข้อมูลสำเร็จ\nตำแหน่งไฟล์: {dlg.FileName}",
                    "สำรองข้อมูลสำเร็จ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "ไม่สามารถสำรองข้อมูลได้", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void RestoreDb_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "เลือกไฟล์ฐานข้อมูล SQLite ที่ต้องการกู้คืน",
            Filter = "SQLite Database (*.db)|*.db|All Files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            var confirm = MessageBox.Show(
                "การกู้คืนจะแทนที่ข้อมูลปัจจุบันทั้งหมด (ระบบจะสำรองไฟล์เดิมเก็บไว้ให้อัตโนมัติก่อน)\n\nต้องการดำเนินการต่อหรือไม่?",
                "ยืนยันการกู้คืนฐานข้อมูล",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                var safetyPath = _db.RestoreDatabase(dlg.FileName);
                ReloadFilterCategories();
                RefreshAll();
                MessageBox.Show(
                    $"กู้คืนฐานข้อมูลสำเร็จ!\nสำรองข้อมูลเดิมไว้ที่:\n{safetyPath}",
                    "กู้คืนสำเร็จ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ไม่สามารถกู้คืนฐานข้อมูลได้:\n{ex.Message}", "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OpenDbFolder_Click(object sender, RoutedEventArgs e)
    {
        var dir = System.IO.Path.GetDirectoryName(_db.DbPath);
        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_db.DbPath}\"") { UseShellExecute = true });
        }
    }

    // ───────────────────────── UI Helpers ─────────────────────────

    private static FrameworkElement BuildEmptyState(string title, string subtitle)
    {
        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 32, 0, 32)
        };
        var iconCircle = new Border
        {
            Width = 52,
            Height = 52,
            CornerRadius = new CornerRadius(16),
            Background = FormatHelper.BrushFromHex("#F1F5F9"),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 12)
        };
        iconCircle.Child = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M19,3H5C3.9,3 3,3.9 3,5V19C3,20.1 3.9,21 5,21H19C20.1,21 21,20.1 21,19V5C21,3.9 20.1,3 19,3ZM14,17H7V15H14V17ZM17,13H7V11H17V13ZM17,9H7V7H17V9Z"),
            Fill = FormatHelper.BrushFromHex("#94A3B8"),
            Width = 24,
            Height = 24,
            Stretch = Stretch.Uniform
        };
        panel.Children.Add(iconCircle);
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 14.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = FormatHelper.BrushFromHex("#475569"),
            HorizontalAlignment = HorizontalAlignment.Center
        });
        panel.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 12.5,
            Foreground = FormatHelper.BrushFromHex("#94A3B8"),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        });
        return panel;
    }

    private static System.Windows.Shapes.Path CreateIconPath(string geometryData, double size)
    {
        return new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(geometryData),
            Fill = FormatHelper.BrushFromHex("#64748B"),
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform
        };
    }
}
