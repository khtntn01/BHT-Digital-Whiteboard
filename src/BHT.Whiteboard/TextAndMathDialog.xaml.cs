using System.Windows;
using System.Windows.Controls;

namespace BHT.Whiteboard;

public partial class TextAndMathDialog : Window
{
    public bool IsMathMode => ModeTabs.SelectedItem == TabMath;
    public string ResultText => TxtInput.Text;
    public string ResultLatex => TxtLatex.Text;
    public string SelectedFontFamily => (CmbFont.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Segoe UI";
    public double SelectedFontSize => double.TryParse((CmbFontSize.SelectedItem as ComboBoxItem)?.Content?.ToString(), out var sz) ? sz : 24;
    public bool IsBoldSelected => BtnBold.IsChecked == true;
    public bool IsItalicSelected => BtnItalic.IsChecked == true;
    public bool IsUnderlineSelected => BtnUnderline.IsChecked == true;
    public string SelectedAlignment => (CmbAlign.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Left";

    private static readonly string[] ScientificSymbols =
    {
        "±", "×", "÷", "≠", "≈", "≤", "≥", "∞", "√", "∑", "∫", "π",
        "α", "β", "γ", "Δ", "θ", "λ", "μ", "Ω", "°", "℃", "→", "⇌",
        "²", "³", "₁", "₂", "₃", "∠", "⊥", "∥", "△", "∈", "⊂", "∪", "∩"
    };

    private static readonly (string Label, string Latex)[] MathTemplates =
    {
        ("Phân số", @"\frac{a}{b}"),
        ("Căn bậc 2", @"\sqrt{a^2 + b^2}"),
        ("Nghiệm bậc 2", @"x = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}"),
        ("Tích phân", @"\int_{a}^{b} f(x)\,dx"),
        ("Hệ phương trình", @"\begin{cases} ax + by = c \\ dx + ey = f \end{cases}"),
        ("Định luật Ôm", @"I = \frac{U}{R}"),
        ("Hóa học", @"H_2SO_4 + 2NaOH \rightarrow Na_2SO_4 + 2H_2O")
    };

    public TextAndMathDialog(bool startWithMath = false)
    {
        InitializeComponent();

        foreach (var sym in ScientificSymbols)
        {
            var btn = new Button
            {
                Content = sym,
                Width = 30,
                Height = 28,
                Margin = new Thickness(0, 0, 3, 3),
                Style = (Style)FindResource("ActionButtonStyle"),
                Padding = new Thickness(2)
            };
            btn.Click += (_, _) => InsertTextAtCaret(sym);
            SymbolsPanel.Children.Add(btn);
        }

        foreach (var (label, latex) in MathTemplates)
        {
            var btn = new Button
            {
                Content = label,
                Margin = new Thickness(0, 0, 4, 4),
                Style = (Style)FindResource("ActionButtonStyle"),
                Padding = new Thickness(8, 3, 8, 3)
            };
            btn.Click += (_, _) => { TxtLatex.Text = latex; };
            MathTemplatesPanel.Children.Add(btn);
        }

        if (startWithMath) ModeTabs.SelectedItem = TabMath;
        UpdateMathPreview();
    }

    private void InsertTextAtCaret(string s)
    {
        int idx = TxtInput.CaretIndex;
        TxtInput.Text = TxtInput.Text.Insert(idx, s);
        TxtInput.CaretIndex = idx + s.Length;
        TxtInput.Focus();
    }

    private void ModeTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PanelText == null || PanelMath == null) return;
        bool math = ModeTabs.SelectedItem == TabMath;
        PanelText.Visibility = math ? Visibility.Collapsed : Visibility.Visible;
        PanelMath.Visibility = math ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TxtLatex_TextChanged(object sender, TextChangedEventArgs e) => UpdateMathPreview();

    private void UpdateMathPreview()
    {
        if (MathPreview == null) return;
        try
        {
            MathPreview.Formula = TxtLatex.Text;
        }
        catch { }
    }

    private void BtnAccept_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
