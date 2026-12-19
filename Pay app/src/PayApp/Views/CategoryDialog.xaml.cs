using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PayApp.Helpers;
using PayApp.Models;

namespace PayApp.Views;

public partial class CategoryDialog : Window
{
    private static readonly string[] Palette =
    [
        "#10B981", "#059669", "#14B8A6", "#06B6D4", "#0EA5E9",
        "#3B82F6", "#6366F1", "#8B5CF6", "#A855F7", "#EC4899",
        "#F43F5E", "#EF4444", "#F97316", "#64748B"
    ];

    public string CategoryName { get; private set; } = string.Empty;
    public string SelectedColor { get; private set; } = Palette[0];
    public string CategoryType { get; }

    public CategoryDialog(string type, Category? editing = null)
    {
        InitializeComponent();
        CategoryType = type;
        SelectedColor = editing?.Color ?? (type == TxTypes.Income ? "#10B981" : "#F43F5E");

        Title = editing == null ? "เพิ่มหมวดหมู่" : "แก้ไขหมวดหมู่";
        TitleText.Text = editing == null ? "เพิ่มหมวดหมู่ใหม่" : "แก้ไขหมวดหมู่";
        TypeBadgeText.Text = type == TxTypes.Income ? "ประเภท: รายรับ" : "ประเภท: รายจ่าย";

        if (editing != null)
        {
            NameBox.Text = editing.Name;
        }

        BuildPalette();

        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private void BuildPalette()
    {
        ColorPalettePanel.Children.Clear();
        foreach (var hex in Palette)
        {
            bool isSelected = string.Equals(hex, SelectedColor, StringComparison.OrdinalIgnoreCase);
            var border = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 0, 8, 8),
                Background = FormatHelper.BrushFromHex(hex),
                BorderThickness = new Thickness(isSelected ? 3 : 0),
                BorderBrush = isSelected ? FormatHelper.BrushFromHex("#0F172A") : Brushes.Transparent,
                Cursor = Cursors.Hand,
                Tag = hex
            };
            border.Child = isSelected
                ? new TextBlock
                {
                    Text = "✓",
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Bold,
                    FontSize = 15,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
                : null;
            border.MouseLeftButtonDown += (_, _) =>
            {
                SelectedColor = hex;
                BuildPalette();
            };
            ColorPalettePanel.Children.Add(border);
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            ErrorText.Text = "กรุณากรอกชื่อหมวดหมู่";
            ErrorText.Visibility = Visibility.Visible;
            NameBox.Focus();
            return;
        }

        CategoryName = name;
        DialogResult = true;
    }
}
