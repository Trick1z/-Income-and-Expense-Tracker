using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using PayApp.Data;
using PayApp.Models;

namespace PayApp.Views;

public partial class TransactionDialog : Window
{
    private readonly DatabaseService _db;
    private readonly TransactionItem? _editing;
    private bool _isReady;

    public TransactionItem? ResultItem { get; private set; }

    public TransactionDialog(DatabaseService db, TransactionItem? editing = null, string? defaultType = null, DateTime? defaultDate = null)
    {
        InitializeComponent();
        _db = db;
        _editing = editing;

        PaymentCombo.ItemsSource = PaymentMethods.All;

        if (_editing != null)
        {
            Title = "แก้ไขรายการ";
            TitleText.Text = "แก้ไขรายการ";
            SaveButton.Content = "บันทึกการแก้ไข";

            if (_editing.Type == TxTypes.Income) IncomeRadio.IsChecked = true;
            else ExpenseRadio.IsChecked = true;

            AmountBox.Text = _editing.Amount.ToString("0.##", CultureInfo.InvariantCulture);
            DatePickerBox.SelectedDate = _editing.Date;
            PaymentCombo.SelectedItem = PaymentMethods.All.Contains(_editing.PaymentMethod)
                ? _editing.PaymentMethod
                : PaymentMethods.All[0];
            NoteBox.Text = _editing.Note;
        }
        else
        {
            Title = "เพิ่มรายการใหม่";
            TitleText.Text = "เพิ่มรายการใหม่";
            SaveButton.Content = "บันทึกรายการ";

            if (defaultType == TxTypes.Income) IncomeRadio.IsChecked = true;
            else ExpenseRadio.IsChecked = true;

            DatePickerBox.SelectedDate = defaultDate ?? DateTime.Today;
            PaymentCombo.SelectedItem = PaymentMethods.All[0];
        }

        _isReady = true;
        LoadCategories(_editing?.CategoryId);

        Loaded += (_, _) =>
        {
            AmountBox.Focus();
            AmountBox.SelectAll();
        };
    }

    private string CurrentType => IncomeRadio.IsChecked == true ? TxTypes.Income : TxTypes.Expense;

    private void OnTypeChanged(object sender, RoutedEventArgs e)
    {
        if (!_isReady) return;
        LoadCategories(null);
    }

    private void LoadCategories(long? selectId)
    {
        var cats = _db.GetCategories(CurrentType);
        CategoryCombo.ItemsSource = cats;
        if (cats.Count == 0) return;

        if (selectId.HasValue)
        {
            var match = cats.FirstOrDefault(c => c.Id == selectId.Value);
            CategoryCombo.SelectedItem = match ?? cats[0];
        }
        else
        {
            CategoryCombo.SelectedIndex = 0;
        }
    }

    private void AmountBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !Regex.IsMatch(e.Text, @"^[0-9.,]+$");
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var rawAmount = AmountBox.Text.Replace(",", "").Trim();
        if (!decimal.TryParse(rawAmount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            ShowError("กรุณากรอกจำนวนเงินให้ถูกต้อง (มากกว่า 0)");
            AmountBox.Focus();
            return;
        }

        if (amount > 999_999_999m)
        {
            ShowError("จำนวนเงินสูงเกินกำหนด");
            return;
        }

        if (CategoryCombo.SelectedItem is not Category selectedCat)
        {
            ShowError("กรุณาเลือกหมวดหมู่");
            return;
        }

        var date = DatePickerBox.SelectedDate ?? DateTime.Today;
        var payment = PaymentCombo.SelectedItem?.ToString() ?? "เงินสด";

        ResultItem = new TransactionItem
        {
            Id = _editing?.Id ?? 0,
            Type = CurrentType,
            Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero),
            CategoryId = selectedCat.Id,
            PaymentMethod = payment,
            Date = date.Date,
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
