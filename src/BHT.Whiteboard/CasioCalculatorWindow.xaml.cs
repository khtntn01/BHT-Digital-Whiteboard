using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BHT.AI.Recognition;

namespace BHT.Whiteboard;

public partial class CasioCalculatorWindow : Window
{
    private readonly Action<string>? _onPasteToBoard;
    private bool _isDegreeMode = true;
    private double _ansValue;
    private bool _justEvaluated;

    public CasioCalculatorWindow(Action<string>? onPasteToBoard = null)
    {
        InitializeComponent();
        _onPasteToBoard = onPasteToBoard;
        Loaded += CasioCalculatorWindow_Loaded;
    }

    private void CasioCalculatorWindow_Loaded(object sender, RoutedEventArgs e)
    {
        DockToOwnerRight();
        TxtExpression.Focus();
    }

    /// <summary>
    /// Positions the floating calculator on the right side of the Owner window by default.
    /// </summary>
    public void DockToOwnerRight()
    {
        var area = SystemParameters.WorkArea;
        if (Owner != null && Owner.WindowState != WindowState.Minimized)
        {
            double ownerLeft = Owner.WindowState == WindowState.Maximized ? area.Left : Owner.Left;
            double ownerTop = Owner.WindowState == WindowState.Maximized ? area.Top : Owner.Top;
            double ownerWidth = Owner.WindowState == WindowState.Maximized ? area.Width : Owner.ActualWidth;
            double ownerHeight = Owner.WindowState == WindowState.Maximized ? area.Height : Owner.ActualHeight;

            Left = Math.Clamp(ownerLeft + ownerWidth - Width - 22, area.Left, area.Right - Width);
            Top = Math.Clamp(ownerTop + Math.Max(90, (ownerHeight - Height) * 0.45), area.Top, area.Bottom - Height);
        }
        else
        {
            Left = area.Right - Width - 24;
            Top = area.Top + 100;
        }
    }

    private void Body_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void BtnAngleMode_Click(object sender, RoutedEventArgs e)
    {
        _isDegreeMode = !_isDegreeMode;
        BtnAngleMode.Content = _isDegreeMode ? "DEG" : "RAD";
        TxtLcdMode.Text = _isDegreeMode ? "D" : "R";
        if (!string.IsNullOrWhiteSpace(TxtExpression.Text))
            EvaluateExpression();
    }

    private void BtnToken_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string token) return;

        if (_justEvaluated)
        {
            bool startsWithBinaryOp = token is "+" or "-" or "×" or "÷" or "^" or "^2" or "!" or "%";
            if (startsWithBinaryOp)
                TxtExpression.Text = "Ans" + token;
            else
                TxtExpression.Text = token;
            _justEvaluated = false;
        }
        else
        {
            int caret = TxtExpression.CaretIndex;
            string current = TxtExpression.Text ?? "";
            TxtExpression.Text = current.Insert(caret, token);
            TxtExpression.CaretIndex = caret + token.Length;
        }

        TxtExpression.Focus();
        TxtExpression.CaretIndex = TxtExpression.Text.Length;
    }

    private void BtnDel_Click(object sender, RoutedEventArgs e)
    {
        _justEvaluated = false;
        string text = TxtExpression.Text ?? "";
        if (text.Length > 0)
        {
            int caret = Math.Max(1, TxtExpression.CaretIndex);
            if (caret <= text.Length)
            {
                TxtExpression.Text = text.Remove(caret - 1, 1);
                TxtExpression.CaretIndex = caret - 1;
            }
            else
            {
                TxtExpression.Text = text[..^1];
                TxtExpression.CaretIndex = TxtExpression.Text.Length;
            }
        }
        TxtExpression.Focus();
    }

    private void BtnAc_Click(object sender, RoutedEventArgs e)
    {
        _justEvaluated = false;
        TxtExpression.Text = "";
        TxtResult.Text = "0";
        TxtExpression.Focus();
    }

    private void BtnEquals_Click(object sender, RoutedEventArgs e)
    {
        EvaluateExpression();
    }

    private void TxtExpression_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            EvaluateExpression();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Hide();
        }
    }

    private void EvaluateExpression()
    {
        string expr = TxtExpression.Text.Trim();
        if (string.IsNullOrEmpty(expr))
        {
            TxtResult.Text = CasioMathEvaluator.FormatResult(_ansValue);
            return;
        }

        try
        {
            double val = CasioMathEvaluator.Evaluate(expr, _isDegreeMode, _ansValue);
            _ansValue = val;
            TxtResult.Text = CasioMathEvaluator.FormatResult(val);
            TxtLcdStatus.Text = $"Ans = {TxtResult.Text}";
            _justEvaluated = true;
        }
        catch (Exception ex)
        {
            TxtResult.Text = ex is DivideByZeroException or ArithmeticException ? "Math ERROR" : "Syntax ERROR";
            _justEvaluated = false;
        }
    }

    private void BtnPasteToBoard_Click(object sender, RoutedEventArgs e)
    {
        string expr = TxtExpression.Text.Trim();
        if (!string.IsNullOrEmpty(expr) && !_justEvaluated)
            EvaluateExpression();

        if (TxtResult.Text.Contains("ERROR")) return;

        string payload = string.IsNullOrEmpty(expr)
            ? TxtResult.Text
            : $"{expr} = {TxtResult.Text}";
        _onPasteToBoard?.Invoke(payload);
    }
}
