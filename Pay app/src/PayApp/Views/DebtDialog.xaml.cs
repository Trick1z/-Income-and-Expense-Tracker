using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PayApp.Helpers;
using PayApp.Models;

namespace PayApp.Views;

public partial class DebtDialog : Window
{
    private readonly DebtItem? _editing;
    private bool _remainingManuallyEdited;
    private bool _initializing = true;

    public DebtItem? ResultItem { get; private set; }

    public DebtDialog(DebtItem? editing = null)
    {
        InitializeComponent();
        _editing = editing;
        TypeCombo.ItemsSource = DebtTypes.All;

        if (_editing != null)
        {
            Title = "แก้ไขหนี้สิน";
            TitleText.Text = "แก้ไขรายการหนี้สิน";
            SaveButton.Content = "บันทึกการแก้ไข";
            NameBox.Text = _editing.Name;
            TypeCombo.SelectedItem = DebtTypes.All.Contains(_editing.DebtType) ? _editing.DebtType : DebtTypes.All[0];
            CreditorBox.Text = _editing.Creditor;
            TotalBox.Text = _editing.TotalAmount.ToString("0.##", CultureInfo.InvariantCulture);
            RemainingBox.Text = _editing.RemainingAmount.ToString("0.##", CultureInfo.InvariantCulture);
            MonthlyBox.Text = _editing.MonthlyPayment > 0 ? _editing.MonthlyPayment.ToString("0.##", CultureInfo.InvariantCulture) : "";
            InterestBox.Text = _editing.InterestRate > 0 ? _editing.InterestRate.ToString("0.##", CultureInfo.InvariantCulture) : "";
            DueDayBox.Text = _editing.DueDay?.ToString() ?? "";
            NextDueDatePicker.SelectedDate = _editing.NextDueDate;
            NoteBox.Text = _editing.Note;
            _remainingManuallyEdited = true;
        }
        else
        {
            TypeCombo.SelectedIndex = 0;
            NextDueDatePicker.SelectedDate = DateTime.Today.AddDays(30);
        }

        _initializing = false;
        Loaded += (_, _) => NameBox.Focus();
    }

    private void TotalBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing || _remainingManuallyEdited) return;
        RemainingBox.Text = TotalBox.Text;
    }

    private void RemainingBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing) return;
        if (RemainingBox.IsKeyboardFocused) _remainingManuallyEdited = true;
    }

    private void DueDayBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing) return;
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

    private void Numeric_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !Regex.IsMatch(e.Text, @"^[0-9.,]+$");
    }

    private void Int_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !Regex.IsMatch(e.Text, @"^[0-9]+$");
    }

    private static decimal ParseDecimal(string text)
    {
        var clean = text.Replace(",", "").Trim();
        if (string.IsNullOrEmpty(clean)) return 0m;
        return decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) ? v : -1m;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var name = NameBox.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            ShowError("กรุณากรอกชื่อหนี้หรือรายการผ่อน");
            NameBox.Focus();
            return;
        }

        var total = ParseDecimal(TotalBox.Text);
        if (total <= 0)
        {
            ShowError("กรุณากรอกยอดหนี้ทั้งหมดให้ถูกต้อง (มากกว่า 0)");
            TotalBox.Focus();
            return;
        }

        var remaining = string.IsNullOrWhiteSpace(RemainingBox.Text) ? total : ParseDecimal(RemainingBox.Text);
        if (remaining < 0 || remaining > total)
        {
            ShowError("ยอดคงเหลือต้องอยู่ระหว่าง 0 ถึงยอดหนี้ทั้งหมด");
            RemainingBox.Focus();
            return;
        }

        var monthly = ParseDecimal(MonthlyBox.Text);
        if (monthly < 0)
        {
            ShowError("ค่างวดต่อเดือนไม่ถูกต้อง");
            return;
        }

        var interest = 0.0;
        if (!string.IsNullOrWhiteSpace(InterestBox.Text))
        {
            var rawInt = InterestBox.Text.Replace(",", "").Trim();
            if (!double.TryParse(rawInt, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out interest) || interest < 0)
            {
                ShowError("อัตราดอกเบี้ยไม่ถูกต้อง");
                return;
            }
        }

        int? dueDay = null;
        if (!string.IsNullOrWhiteSpace(DueDayBox.Text))
        {
            if (!int.TryParse(DueDayBox.Text.Trim(), out var d) || d < 1 || d > 31)
            {
                ShowError("วันที่ครบกำหนดต้องอยู่ระหว่าง 1 ถึง 31");
                return;
            }
            dueDay = d;
        }

        ResultItem = new DebtItem
        {
            Id = _editing?.Id ?? 0,
            Name = name,
            DebtType = TypeCombo.SelectedItem?.ToString() ?? DebtTypes.All[0],
            Creditor = CreditorBox.Text.Trim(),
            TotalAmount = Math.Round(total, 2, MidpointRounding.AwayFromZero),
            RemainingAmount = Math.Round(remaining, 2, MidpointRounding.AwayFromZero),
            MonthlyPayment = Math.Round(monthly, 2, MidpointRounding.AwayFromZero),
            InterestRate = interest,
            DueDay = dueDay,
            NextDueDate = NextDueDatePicker.SelectedDate?.Date,
            Note = NoteBox.Text.Trim()
        };

        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
