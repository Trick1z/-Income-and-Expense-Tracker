using System.Windows;
using System.Windows.Controls;
using PayApp.Data;
using PayApp.Helpers;
using PayApp.Models;

namespace PayApp.Views;

public partial class DebtHistoryDialog : Window
{
    private readonly DatabaseService _db;
    private readonly long _debtId;
    public bool Changed { get; private set; }

    public DebtHistoryDialog(DatabaseService db, long debtId)
    {
        InitializeComponent();
        _db = db;
        _debtId = debtId;
        Reload();
    }

    private void Reload()
    {
        var debt = _db.GetDebts().FirstOrDefault(d => d.Id == _debtId);
        if (debt == null) return;

        TitleText.Text = $"ประวัติการชำระ: {debt.Name}";
        SubtitleText.Text = $"{debt.DebtType}" + (string.IsNullOrWhiteSpace(debt.Creditor) ? "" : $" • เจ้าหนี้: {debt.Creditor}");
        TotalText.Text = FormatHelper.Currency(debt.TotalAmount);
        PaidText.Text = FormatHelper.Currency(debt.PaidAmount);
        RemainingText.Text = FormatHelper.Currency(debt.RemainingAmount);

        var payments = _db.GetDebtPayments(_debtId);
        HistoryListPanel.Children.Clear();

        if (payments.Count == 0)
        {
            HistoryListPanel.Children.Add(new TextBlock
            {
                Text = "ยังไม่มีประวัติการชำระหนี้",
                FontSize = 13,
                Foreground = FormatHelper.BrushFromHex("#94A3B8"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 36, 0, 36)
            });
            return;
        }

        foreach (var p in payments)
        {
            var row = new Border
            {
                BorderBrush = FormatHelper.BrushFromHex("#F1F5F9"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 10, 12, 10)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel();
            info.Children.Add(new TextBlock
            {
                Text = $"{FormatHelper.ThaiDate(p.PaymentDate)} • {p.PaymentMethod}",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = FormatHelper.BrushFromHex("#0F172A")
            });
            var detail = string.IsNullOrWhiteSpace(p.Note)
                ? (p.TransactionId.HasValue ? "บันทึกในบัญชีรายจ่ายแล้ว" : "ไม่ได้บันทึกเป็นรายจ่าย")
                : p.Note + (p.TransactionId.HasValue ? " • บันทึกในบัญชีแล้ว" : "");
            info.Children.Add(new TextBlock
            {
                Text = detail,
                FontSize = 11.5,
                Foreground = FormatHelper.BrushFromHex("#64748B")
            });
            Grid.SetColumn(info, 0);
            grid.Children.Add(info);

            var amt = new TextBlock
            {
                Text = FormatHelper.Currency(p.Amount),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = FormatHelper.BrushFromHex("#059669"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 10, 0)
            };
            Grid.SetColumn(amt, 1);
            grid.Children.Add(amt);

            var delBtn = new Button
            {
                Content = "ยกเลิก",
                Style = (Style)FindResource("SecondaryButton"),
                Padding = new Thickness(9, 4, 9, 4),
                FontSize = 11.5,
                ToolTip = "ลบรายการจ่ายนี้และคืนยอดหนี้คงเหลือ"
            };
            delBtn.Click += (_, _) =>
            {
                var confirm = MessageBox.Show(
                    $"ต้องการยกเลิกการจ่าย {FormatHelper.Currency(p.Amount)} วันที่ {FormatHelper.ThaiDate(p.PaymentDate)} หรือไม่?\nยอดหนี้คงเหลือจะถูกคืนกลับ และรายการรายจ่ายที่เชื่อมอยู่จะถูกลบด้วย",
                    "ยืนยันการยกเลิกการชำระ",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (confirm == MessageBoxResult.Yes)
                {
                    _db.DeleteDebtPayment(p.Id, alsoDeleteTransaction: true);
                    Changed = true;
                    Reload();
                }
            };
            Grid.SetColumn(delBtn, 2);
            grid.Children.Add(delBtn);

            row.Child = grid;
            HistoryListPanel.Children.Add(row);
        }
    }
}
