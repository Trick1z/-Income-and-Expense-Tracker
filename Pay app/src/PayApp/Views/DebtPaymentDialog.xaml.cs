using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using PayApp.Helpers;
using PayApp.Models;

namespace PayApp.Views;

public partial class DebtPaymentDialog : Window
{
    private readonly DebtItem _debt;

    public decimal PaidAmount { get; private set; }
    public DateTime PaymentDate { get; private set; }
    public string PaymentMethod { get; private set; } = "โอนเงิน";
    public string Note { get; private set; } = string.Empty;
    public bool RecordAsExpense { get; private set; } = true;
    public bool AdvanceDueDate { get; private set; } = true;

    public DebtPaymentDialog(DebtItem debt)
    {
        InitializeComponent();
        _debt = debt;

        DebtTitleText.Text = $"{debt.Name} • {debt.DebtType}";
        RemainingText.Text = FormatHelper.Currency(debt.RemainingAmount);
        PaymentCombo.ItemsSource = PaymentMethods.All;
        PaymentCombo.SelectedItem = "โอนเงิน";
        DatePickerBox.SelectedDate = DateTime.Today;

        decimal suggested = debt.MonthlyPayment > 0
            ? Math.Min(debt.MonthlyPayment, debt.RemainingAmount)
            : debt.RemainingAmount;
        AmountBox.Text = suggested.ToString("0.##", CultureInfo.InvariantCulture);

        if (!debt.DueDay.HasValue || !debt.NextDueDate.HasValue)
        {
            AdvanceDueCheck.IsChecked = false;
            AdvanceDueCheck.IsEnabled = false;
        }

        Loaded += (_, _) =>
        {
            AmountBox.Focus();
            AmountBox.SelectAll();
        };
    }

    private void PayFull_Click(object sender, RoutedEventArgs e)
    {
        AmountBox.Text = _debt.RemainingAmount.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private void AmountBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !Regex.IsMatch(e.Text, @"^[0-9.,]+$");
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        var clean = AmountBox.Text.Replace(",", "").Trim();
        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amt) || amt <= 0)
        {
            ErrorText.Text = "กรุณากรอกจำนวนเงินที่ชำระให้ถูกต้อง (มากกว่า 0)";
            ErrorText.Visibility = Visibility.Visible;
            AmountBox.Focus();
            return;
        }

        PaidAmount = Math.Round(amt, 2, MidpointRounding.AwayFromZero);
        PaymentDate = DatePickerBox.SelectedDate?.Date ?? DateTime.Today;
        PaymentMethod = PaymentCombo.SelectedItem?.ToString() ?? "โอนเงิน";
        Note = NoteBox.Text.Trim();
        RecordAsExpense = RecordExpenseCheck.IsChecked == true;
        AdvanceDueDate = AdvanceDueCheck.IsChecked == true;
        DialogResult = true;
    }
}
