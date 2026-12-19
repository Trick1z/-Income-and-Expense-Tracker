using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PayApp.Data;
using PayApp.Helpers;
using PayApp.Models;

namespace PayApp.Views;

public partial class ScheduledDialog : Window
{
    private readonly DatabaseService _db;
    private readonly ScheduledItem? _editing;
    private bool _isReady;

    public ScheduledItem? ResultItem { get; private set; }

    public ScheduledDialog(DatabaseService db, ScheduledItem? editing = null, string? defaultType = null)
    {
        InitializeComponent();
        _db = db;
        _editing = editing;
        PaymentCombo.ItemsSource = PaymentMethods.All;

        if (_editing != null)
        {
            Title = "แก้ไขกำหนดการ";
            TitleText.Text = "แก้ไขกำหนดการรายรับ-รายจ่าย";
            SaveButton.Content = "บันทึกการแก้ไข";
            if (_editing.IsIncome) IncomeRadio.IsChecked = true;
            else ExpenseRadio.IsChecked = true;

            NameBox.Text = _editing.Title;
            AmountBox.Text = _editing.Amount.ToString("0.##", CultureInfo.InvariantCulture);
            PaymentCombo.SelectedItem = PaymentMethods.All.Contains(_editing.PaymentMethod)
                ? _editing.PaymentMethod
                : PaymentMethods.All[0];

            foreach (ComboBoxItem item in FrequencyCombo.Items)
            {
                if (item.Tag?.ToString() == _editing.Frequency)
                {
                    FrequencyCombo.SelectedItem = item;
                    break;
                }
            }
            DueDayBox.Text = _editing.DueDay?.ToString() ?? "";
            NextDueDatePicker.SelectedDate = _editing.NextDueDate;
            NoteBox.Text = _editing.Note;
        }
        else
        {
            if (defaultType == TxTypes.Income) IncomeRadio.IsChecked = true;
            else ExpenseRadio.IsChecked = true;

            PaymentCombo.SelectedItem = "โอนเงิน";
            DueDayBox.Text = DateTime.Today.Day.ToString();
            NextDueDatePicker.SelectedDate = DateTime.Today;
        }

        _isReady = true;
        UpdateDueDayVisibility();
        LoadCategories(_editing?.CategoryId);
        Loaded += (_, _) => NameBox.Focus();
    }

    private string CurrentType => IncomeRadio.IsChecked == true ? TxTypes.Income : TxTypes.Expense;
    private string CurrentFreq => (FrequencyCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? Frequencies.Monthly;

    private void OnTypeChanged(object sender, RoutedEventArgs e)
    {
        if (!_isReady) return;
        LoadCategories(null);
    }

    private void FrequencyCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isReady) return;
        UpdateDueDayVisibility();
    }

    private void UpdateDueDayVisibility()
    {
        DueDayPanel.Visibility = CurrentFreq == Frequencies.Monthly ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DueDayBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isReady || CurrentFreq != Frequencies.Monthly) return;
        if (int.TryParse(DueDayBox.Text.Trim(), out var day) && day >= 1 && day <= 31)
        {
            var candidate = FormatHelper.ComputeMonthlyDate(DateTime.Today.Year, DateTime.Today.Month, day);
            if (candidate < DateTime.Today)
            {
                var nextM = DateTime.Today.AddMonths(1);
                candidate = FormatHelper.ComputeMonthlyDate(nextM.Year, nextM.Month, day);
            }
            NextDueDatePicker.SelectedDate = candidate;
        }
    }

    private void LoadCategories(long? selectId)
    {
        var cats = _db.GetCategories(CurrentType);
        CategoryCombo.ItemsSource = cats;
        if (cats.Count == 0) return;

        if (selectId.HasValue)
        {
            CategoryCombo.SelectedItem = cats.FirstOrDefault(c => c.Id == selectId.Value) ?? cats[0];
        }
        else
        {
            CategoryCombo.SelectedIndex = 0;
        }
    }

    private void Numeric_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !Regex.IsMatch(e.Text, @"^[0-9.,]+$");
    }

    private void Int_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !Regex.IsMatch(e.Text, @"^[0-9]+$");
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var title = NameBox.Text.Trim();
        if (string.IsNullOrEmpty(title))
        {
            ShowError("กรุณากรอกชื่อรายการ");
            NameBox.Focus();
            return;
        }

        var clean = AmountBox.Text.Replace(",", "").Trim();
        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amt) || amt <= 0)
        {
            ShowError("กรุณากรอกจำนวนเงินให้ถูกต้อง (มากกว่า 0)");
            AmountBox.Focus();
            return;
        }

        if (CategoryCombo.SelectedItem is not Category cat)
        {
            ShowError("กรุณาเลือกหมวดหมู่");
            return;
        }

        int? dueDay = null;
        if (CurrentFreq == Frequencies.Monthly)
        {
            if (int.TryParse(DueDayBox.Text.Trim(), out var d) && d >= 1 && d <= 31)
                dueDay = d;
            else
                dueDay = (NextDueDatePicker.SelectedDate ?? DateTime.Today).Day;
        }

        ResultItem = new ScheduledItem
        {
            Id = _editing?.Id ?? 0,
            Title = title,
            Type = CurrentType,
            Amount = Math.Round(amt, 2, MidpointRounding.AwayFromZero),
            CategoryId = cat.Id,
            PaymentMethod = PaymentCombo.SelectedItem?.ToString() ?? "โอนเงิน",
            Frequency = CurrentFreq,
            DueDay = dueDay,
            NextDueDate = (NextDueDatePicker.SelectedDate ?? DateTime.Today).Date,
            IsActive = _editing?.IsActive ?? true,
            Note = NoteBox.Text.Trim()
        };

        DialogResult = true;
    }

    private void ShowError(string msg)
    {
        ErrorText.Text = msg;
        ErrorText.Visibility = Visibility.Visible;
    }
}
