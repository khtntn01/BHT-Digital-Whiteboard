using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BHT.AI.Recognition;

namespace BHT.Whiteboard;

public partial class CasioCalculatorWindow : Window
{
    private sealed record MenuItemDef(CasioMode Mode, string Icon, string Title, string ShortCode);

    private static readonly MenuItemDef[] MenuItems =
    [
        new(CasioMode.Calculate,    "÷×\n+−",  "1:Calculate (Tính toán)",      "COMP"),
        new(CasioMode.Complex,      "i ∠",     "2:Complex (Số phức)",          "CMPLX"),
        new(CasioMode.BaseN,        "2 8\n10 16","3:Base-N (Hệ cơ số)",        "BASE"),
        new(CasioMode.Matrix,       "[∷]",     "4:Matrix (Ma trận)",           "MAT"),
        new(CasioMode.Vector,       "↗↙",      "5:Vector (Véctơ 3D)",          "VCT"),
        new(CasioMode.Statistics,   "▊▋▌",     "6:Statistics (Thống kê)",      "STAT"),
        new(CasioMode.Distribution, "⩀",       "7:Distribution (Phân phối)",   "DIST"),
        new(CasioMode.Table,        "⊞",       "8:Table (Bảng giá trị)",       "TABLE"),
        new(CasioMode.Equation,     "x=y",     "9:Equation/Func (Giải PT/Hệ)", "EQN"),
        new(CasioMode.Inequality,   "x>0",     "A:Inequality (Bất PT)",        "INEQ"),
        new(CasioMode.Ratio,        "a:b",     "B:Ratio (Tỉ lệ thức)",         "RATIO"),
        new(CasioMode.Verify,       "∫ d/x",   "C:Giải tích (∫, d/dx, Σ, SOLVE)", "CALC")
    ];

    private readonly Action<string>? _onPasteToBoard;
    private readonly Dictionary<string, double> _vars = new(StringComparer.OrdinalIgnoreCase)
    {
        ["A"] = 0, ["B"] = 0, ["C"] = 0, ["D"] = 0, ["E"] = 0, ["F"] = 0, ["X"] = 0, ["Y"] = 0, ["M"] = 0
    };

    private bool _isDegreeMode = true;
    private bool _shiftActive;
    private bool _alphaActive;
    private bool _showFraction;
    private double _ansValue;
    private double _lastNumericResult;
    private bool _justEvaluated;

    private CasioMode _currentMode = CasioMode.Calculate;
    private bool _inMenuGrid;
    private int _menuCursorIndex;
    private string _lastModeReport = "";

    public CasioCalculatorWindow(Action<string>? onPasteToBoard = null)
    {
        InitializeComponent();
        _onPasteToBoard = onPasteToBoard;
        BuildMenuIconGrid();
        Loaded += (_, _) =>
        {
            DockToOwnerRight();
            TxtExpression.Focus();
        };
    }

    public void DockToOwnerRight()
    {
        var area = SystemParameters.WorkArea;
        if (Owner != null && Owner.WindowState != WindowState.Minimized)
        {
            double ownerLeft = Owner.WindowState == WindowState.Maximized ? area.Left : Owner.Left;
            double ownerTop = Owner.WindowState == WindowState.Maximized ? area.Top : Owner.Top;
            double ownerWidth = Owner.WindowState == WindowState.Maximized ? area.Width : Owner.ActualWidth;
            double ownerHeight = Owner.WindowState == WindowState.Maximized ? area.Height : Owner.ActualHeight;

            Left = Math.Clamp(ownerLeft + ownerWidth - Width - 18, area.Left, area.Right - Width);
            Top = Math.Clamp(ownerTop + Math.Max(70, (ownerHeight - Height) * 0.45), area.Top, area.Bottom - Height);
        }
        else
        {
            Left = area.Right - Width - 20;
            Top = area.Top + 70;
        }
    }

    private void Body_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && e.OriginalSource is not TextBox)
            DragMove();
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Hide();

    private void UpdateIndicators()
    {
        IndShift.Visibility = _shiftActive ? Visibility.Visible : Visibility.Collapsed;
        IndAlpha.Visibility = _alphaActive ? Visibility.Visible : Visibility.Collapsed;
        TxtLcdAngle.Text = _isDegreeMode ? "D" : "R";
        TxtLcdStatus.Text = $"Ans={CasioMathEvaluator.FormatResult(_ansValue)}  M={CasioMathEvaluator.FormatResult(_vars["M"])}";
    }

    private void ClearModifiers()
    {
        _shiftActive = false;
        _alphaActive = false;
        UpdateIndicators();
    }

    private void BtnShift_Click(object sender, RoutedEventArgs e)
    {
        _shiftActive = !_shiftActive;
        if (_shiftActive) _alphaActive = false;
        UpdateIndicators();
    }

    private void BtnAlpha_Click(object sender, RoutedEventArgs e)
    {
        _alphaActive = !_alphaActive;
        if (_alphaActive) _shiftActive = false;
        UpdateIndicators();
    }

    private void BtnAngleMode_Click(object sender, RoutedEventArgs e)
    {
        _isDegreeMode = !_isDegreeMode;
        UpdateIndicators();
        if (!_inMenuGrid && _currentMode == CasioMode.Calculate && !string.IsNullOrWhiteSpace(TxtExpression.Text))
            EvaluateCalculateExpression();
    }

    #region Authentic ClassWiz MENU Icon Grid

    private void BuildMenuIconGrid()
    {
        MenuIconGrid.Children.Clear();
        for (int i = 0; i < MenuItems.Length; i++)
        {
            int idx = i;
            var item = MenuItems[i];
            var btn = new Button
            {
                Style = (Style)FindResource("MenuTileBtn"),
                Content = new TextBlock
                {
                    Text = item.Icon,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    FontFamily = new FontFamily("Consolas"),
                    TextAlignment = TextAlignment.Center,
                    Foreground = idx == _menuCursorIndex ? new SolidColorBrush(Color.FromRgb(216, 228, 212)) : new SolidColorBrush(Color.FromRgb(15, 23, 42))
                },
                Background = idx == _menuCursorIndex ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : Brushes.Transparent,
                ToolTip = item.Title
            };
            btn.Click += (_, _) =>
            {
                _menuCursorIndex = idx;
                EnterMode(item.Mode);
            };
            MenuIconGrid.Children.Add(btn);
        }
        TxtMenuSelectedTitle.Text = MenuItems[_menuCursorIndex].Title;
    }

    private void BtnMenu_Click(object sender, RoutedEventArgs e)
    {
        ClearModifiers();
        _inMenuGrid = !_inMenuGrid;
        if (_inMenuGrid)
        {
            LcdCalcView.Visibility = Visibility.Collapsed;
            LcdModeView.Visibility = Visibility.Collapsed;
            LcdMenuView.Visibility = Visibility.Visible;
            TxtLcdModeName.Text = "MENU";
            BuildMenuIconGrid();
        }
        else
        {
            EnterMode(_currentMode);
        }
    }

    private void BtnNav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string dir) return;
        if (_inMenuGrid)
        {
            _menuCursorIndex = dir switch
            {
                "Left" => (_menuCursorIndex + MenuItems.Length - 1) % MenuItems.Length,
                "Right" => (_menuCursorIndex + 1) % MenuItems.Length,
                "Up" => (_menuCursorIndex + MenuItems.Length - 4) % MenuItems.Length,
                "Down" => (_menuCursorIndex + 4) % MenuItems.Length,
                _ => _menuCursorIndex
            };
            BuildMenuIconGrid();
            return;
        }

        if (_currentMode == CasioMode.Calculate)
        {
            int caret = TxtExpression.CaretIndex;
            if (dir == "Left" && caret > 0) TxtExpression.CaretIndex = caret - 1;
            else if (dir == "Right" && caret < TxtExpression.Text.Length) TxtExpression.CaretIndex = caret + 1;
            TxtExpression.Focus();
        }
    }

    private void EnterMode(CasioMode mode)
    {
        _currentMode = mode;
        _inMenuGrid = false;
        _lastModeReport = "";
        LcdMenuView.Visibility = Visibility.Collapsed;

        var meta = MenuItems.First(m => m.Mode == mode);
        TxtLcdModeName.Text = meta.ShortCode;
        _menuCursorIndex = Array.IndexOf(MenuItems, meta);

        if (mode == CasioMode.Calculate)
        {
            LcdModeView.Visibility = Visibility.Collapsed;
            LcdCalcView.Visibility = Visibility.Visible;
            TxtExpression.Focus();
            return;
        }

        LcdCalcView.Visibility = Visibility.Collapsed;
        LcdModeView.Visibility = Visibility.Visible;
        BuildModePanel(mode);
    }

    #endregion

    #region Calculate Keypad Handlers

    private void InsertToken(string token)
    {
        if (_inMenuGrid) return;
        if (_currentMode != CasioMode.Calculate) return;

        if (_justEvaluated)
        {
            bool cont = token is "+" or "-" or "×" or "÷" or "^" or "^2" or "^3" or "^-1" or "!" or "%";
            TxtExpression.Text = cont ? "Ans" + token : token;
            _justEvaluated = false;
        }
        else
        {
            int caret = TxtExpression.CaretIndex;
            TxtExpression.Text = (TxtExpression.Text ?? "").Insert(caret, token);
            TxtExpression.CaretIndex = caret + token.Length;
        }
        TxtExpression.Focus();
        TxtExpression.CaretIndex = TxtExpression.Text.Length;
    }

    private void BtnToken_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string token) return;
        if (_inMenuGrid && int.TryParse(token, out int digit) && digit >= 1 && digit <= 9)
        {
            EnterMode(MenuItems[digit - 1].Mode);
            return;
        }
        ClearModifiers();
        InsertToken(token);
    }

    private void BtnShiftKey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string raw) return;
        var parts = raw.Split('|');
        string chosen = (_shiftActive && parts.Length > 1) ? parts[1] : parts[0];
        ClearModifiers();
        InsertToken(chosen);
    }

    private void BtnAlphaKey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string raw) return;
        var parts = raw.Split('|');
        string chosen = (_alphaActive && parts.Length > 1) ? parts[1] : parts[0];
        ClearModifiers();
        InsertToken(chosen);
    }

    private void BtnDel_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMode != CasioMode.Calculate) return;
        _justEvaluated = false;
        string t = TxtExpression.Text ?? "";
        if (t.Length > 0)
        {
            int c = Math.Max(1, TxtExpression.CaretIndex);
            TxtExpression.Text = c <= t.Length ? t.Remove(c - 1, 1) : t[..^1];
            TxtExpression.CaretIndex = Math.Max(0, c - 1);
        }
        TxtExpression.Focus();
    }

    private void BtnAc_Click(object sender, RoutedEventArgs e)
    {
        ClearModifiers();
        if (_inMenuGrid) { EnterMode(CasioMode.Calculate); return; }
        if (_currentMode != CasioMode.Calculate) { EnterMode(CasioMode.Calculate); return; }
        _justEvaluated = false;
        _showFraction = false;
        TxtExpression.Text = "";
        TxtSubNote.Text = "";
        TxtResult.Text = "0";
        TxtExpression.Focus();
    }

    private void BtnEquals_Click(object sender, RoutedEventArgs e)
    {
        if (_inMenuGrid) { EnterMode(MenuItems[_menuCursorIndex].Mode); return; }
        if (_currentMode == CasioMode.Calculate) EvaluateCalculateExpression();
    }

    private void TxtExpression_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; EvaluateCalculateExpression(); }
        else if (e.Key == Key.Escape) { e.Handled = true; Hide(); }
    }

    private void EvaluateCalculateExpression()
    {
        string expr = TxtExpression.Text.Trim();
        if (string.IsNullOrEmpty(expr)) return;
        try
        {
            double val = CasioMathEvaluator.Evaluate(expr, _isDegreeMode, _ansValue, _vars);
            _ansValue = val;
            _lastNumericResult = val;
            _showFraction = false;
            TxtResult.Text = CasioMathEvaluator.FormatResult(val);
            string frac = CasioClassWizEngine.ToFractionString(val);
            TxtSubNote.Text = frac != TxtResult.Text ? $"Phân số: {frac}" : "";
            _justEvaluated = true;
            UpdateIndicators();
        }
        catch (Exception ex)
        {
            TxtResult.Text = ex is DivideByZeroException or ArithmeticException ? "Math ERROR" : "Syntax ERROR";
            TxtSubNote.Text = "";
            _justEvaluated = false;
        }
    }

    private void BtnToggleFrac_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMode != CasioMode.Calculate) return;
        _showFraction = !_showFraction;
        TxtResult.Text = _showFraction
            ? CasioClassWizEngine.ToFractionString(_lastNumericResult)
            : CasioMathEvaluator.FormatResult(_lastNumericResult);
    }

    private void BtnDmsFact_Click(object sender, RoutedEventArgs e)
    {
        bool shift = _shiftActive;
        ClearModifiers();
        if (_currentMode != CasioMode.Calculate) return;
        if (shift && Math.Abs(_lastNumericResult - Math.Round(_lastNumericResult)) < 1e-6)
        {
            string f = CasioClassWizEngine.PrimeFactorize((long)Math.Round(_lastNumericResult));
            TxtSubNote.Text = $"FACT: {f}";
            TxtResult.Text = f;
        }
        else
        {
            string dms = CasioClassWizEngine.ToDmsString(_lastNumericResult);
            TxtSubNote.Text = "Độ-Phút-Giây:";
            TxtResult.Text = dms;
        }
    }

    private void BtnEngAbs_Click(object sender, RoutedEventArgs e)
    {
        bool shift = _shiftActive;
        ClearModifiers();
        if (shift) { InsertToken("abs("); return; }
        if (_currentMode != CasioMode.Calculate) return;
        TxtResult.Text = _lastNumericResult.ToString("0.######E+0", CultureInfo.InvariantCulture);
    }

    private void BtnStoRcl_Click(object sender, RoutedEventArgs e)
    {
        bool rcl = _shiftActive;
        ClearModifiers();
        if (rcl)
        {
            TxtSubNote.Text = $"A={_vars["A"]:0.##} B={_vars["B"]:0.##} C={_vars["C"]:0.##} M={_vars["M"]:0.##}";
        }
        else
        {
            _vars["A"] = _lastNumericResult;
            TxtSubNote.Text = $"Đã lưu {_lastNumericResult:0.####} → A";
        }
        UpdateIndicators();
    }

    private void BtnMemory_Click(object sender, RoutedEventArgs e)
    {
        bool sub = _shiftActive;
        ClearModifiers();
        _vars["M"] += sub ? -_lastNumericResult : _lastNumericResult;
        TxtSubNote.Text = $"M = {CasioMathEvaluator.FormatResult(_vars["M"])}";
        UpdateIndicators();
    }

    private void BtnOptn_Click(object sender, RoutedEventArgs e) => BtnMenu_Click(sender, e);

    private void BtnCalcSolve_Click(object sender, RoutedEventArgs e)
    {
        bool isSolve = _shiftActive;
        ClearModifiers();
        if (isSolve) { EnterMode(CasioMode.Verify); return; }
        EnterMode(CasioMode.Table);
    }

    private void BtnCalculusKey_Click(object sender, RoutedEventArgs e)
    {
        ClearModifiers();
        EnterMode(CasioMode.Verify);
    }

    private void BtnPasteToBoard_Click(object sender, RoutedEventArgs e)
    {
        string payload;
        if (!_inMenuGrid && _currentMode == CasioMode.Calculate)
        {
            string expr = TxtExpression.Text.Trim();
            if (!string.IsNullOrEmpty(expr) && !_justEvaluated) EvaluateCalculateExpression();
            if (TxtResult.Text.Contains("ERROR")) return;
            payload = string.IsNullOrEmpty(expr) ? TxtResult.Text : $"{expr} = {TxtResult.Text}";
        }
        else
        {
            payload = _lastModeReport.Trim();
        }
        if (!string.IsNullOrEmpty(payload))
            _onPasteToBoard?.Invoke(payload);
    }

    #endregion

    #region Interactive Sub-Panels for All 11 Advanced ClassWiz Modes

    private static TextBox MakeLcdBox(string text, double width = 56) => new()
    {
        Text = text,
        Width = width,
        FontFamily = new FontFamily("Consolas"),
        FontSize = 11.5,
        Padding = new Thickness(3, 1, 3, 1),
        Margin = new Thickness(2, 1, 2, 1),
        Background = new SolidColorBrush(Color.FromRgb(236, 245, 232)),
        BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
        BorderThickness = new Thickness(1)
    };

    private static TextBlock MakeLcdLabel(string text, bool bold = false) => new()
    {
        Text = text,
        FontFamily = new FontFamily("Consolas"),
        FontSize = 11,
        FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
        Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(1, 1, 2, 1)
    };

    private static Button MakeLcdBtn(string text, Action onClick)
    {
        var btn = new Button
        {
            Content = text,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(2, 2, 2, 2),
            Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            Foreground = new SolidColorBrush(Color.FromRgb(216, 228, 212)),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static double P(TextBox tb, double fallback = 0) =>
        double.TryParse(tb.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

    private void BuildModePanel(CasioMode mode)
    {
        LcdModeHost.Children.Clear();
        var outBox = new TextBlock
        {
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(6, 78, 59)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 3, 2, 2)
        };
        void SetOut(string s) { outBox.Text = s; _lastModeReport = s; }

        switch (mode)
        {
            case CasioMode.Complex:
            {
                var a = MakeLcdBox("3", 42); var b = MakeLcdBox("4", 42);
                var c = MakeLcdBox("1", 42); var d = MakeLcdBox("-2", 42);
                var r1 = new WrapPanel(); r1.Children.Add(MakeLcdLabel("z₁=")); r1.Children.Add(a); r1.Children.Add(MakeLcdLabel("+")); r1.Children.Add(b); r1.Children.Add(MakeLcdLabel("i"));
                var r2 = new WrapPanel(); r2.Children.Add(MakeLcdLabel("z₂=")); r2.Children.Add(c); r2.Children.Add(MakeLcdLabel("+")); r2.Children.Add(d); r2.Children.Add(MakeLcdLabel("i"));
                var ops = new WrapPanel();
                foreach (var op in new[] { "+", "-", "×", "÷", "Conj" })
                {
                    string o = op;
                    ops.Children.Add(MakeLcdBtn(o, () =>
                    {
                        try { SetOut(CasioClassWizEngine.ComputeComplexReport(P(a), P(b), P(c), P(d), o, _isDegreeMode)); }
                        catch (Exception ex) { SetOut("ERROR: " + ex.Message); }
                    }));
                }
                LcdModeHost.Children.Add(r1); LcdModeHost.Children.Add(r2); LcdModeHost.Children.Add(ops); LcdModeHost.Children.Add(outBox);
                break;
            }
            case CasioMode.BaseN:
            {
                var inp = MakeLcdBox("255", 110);
                var cmb = new ComboBox { FontSize = 10.5, Margin = new Thickness(2) };
                cmb.Items.Add("DEC (10)"); cmb.Items.Add("HEX (16)"); cmb.Items.Add("BIN (2)"); cmb.Items.Add("OCT (8)");
                cmb.SelectedIndex = 0;
                var row = new WrapPanel(); row.Children.Add(MakeLcdLabel("Số:")); row.Children.Add(inp); row.Children.Add(cmb);
                row.Children.Add(MakeLcdBtn("Đổi", () =>
                {
                    int bs = cmb.SelectedIndex switch { 1 => 16, 2 => 2, 3 => 8, _ => 10 };
                    try { SetOut(CasioClassWizEngine.ConvertBaseAll(inp.Text, bs)); }
                    catch { SetOut("Syntax ERROR"); }
                }));
                LcdModeHost.Children.Add(row); LcdModeHost.Children.Add(outBox);
                SetOut(CasioClassWizEngine.ConvertBaseAll("255", 10));
                break;
            }
            case CasioMode.Matrix:
            {
                var a = new[] { MakeLcdBox("1", 34), MakeLcdBox("2", 34), MakeLcdBox("3", 34), MakeLcdBox("4", 34) };
                var b = new[] { MakeLcdBox("2", 34), MakeLcdBox("0", 34), MakeLcdBox("1", 34), MakeLcdBox("2", 34) };
                var rowA = new WrapPanel(); rowA.Children.Add(MakeLcdLabel("A:")); foreach (var x in a) rowA.Children.Add(x);
                var rowB = new WrapPanel(); rowB.Children.Add(MakeLcdLabel("B:")); foreach (var x in b) rowB.Children.Add(x);
                double[,] MA() => new[,] { { P(a[0]), P(a[1]) }, { P(a[2]), P(a[3]) } };
                double[,] MB() => new[,] { { P(b[0]), P(b[1]) }, { P(b[2]), P(b[3]) } };
                var ops = new WrapPanel();
                ops.Children.Add(MakeLcdBtn("A+B", () => SetOut(CasioClassWizEngine.FormatMatrix(CasioClassWizEngine.AddMatrix(MA(), MB(), 1)))));
                ops.Children.Add(MakeLcdBtn("A×B", () => SetOut(CasioClassWizEngine.FormatMatrix(CasioClassWizEngine.MultiplyMatrix(MA(), MB())))));
                ops.Children.Add(MakeLcdBtn("detA", () => SetOut($"det(A) = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.Determinant(MA()))}")));
                ops.Children.Add(MakeLcdBtn("A⁻¹", () => { try { SetOut(CasioClassWizEngine.FormatMatrix(CasioClassWizEngine.InverseMatrix(MA()))); } catch (Exception ex) { SetOut(ex.Message); } }));
                ops.Children.Add(MakeLcdBtn("Aᵀ", () => SetOut(CasioClassWizEngine.FormatMatrix(CasioClassWizEngine.TransposeMatrix(MA())))));
                LcdModeHost.Children.Add(rowA); LcdModeHost.Children.Add(rowB); LcdModeHost.Children.Add(ops); LcdModeHost.Children.Add(outBox);
                break;
            }
            case CasioMode.Vector:
            {
                var a = new[] { MakeLcdBox("1", 38), MakeLcdBox("2", 38), MakeLcdBox("3", 38) };
                var b = new[] { MakeLcdBox("4", 38), MakeLcdBox("-1", 38), MakeLcdBox("2", 38) };
                var rA = new WrapPanel(); rA.Children.Add(MakeLcdLabel("a=")); foreach (var x in a) rA.Children.Add(x);
                var rB = new WrapPanel(); rB.Children.Add(MakeLcdLabel("b=")); foreach (var x in b) rB.Children.Add(x);
                LcdModeHost.Children.Add(rA); LcdModeHost.Children.Add(rB);
                LcdModeHost.Children.Add(MakeLcdBtn("Tính a·b, a×b, góc", () =>
                    SetOut(CasioClassWizEngine.ComputeVectorReport(a.Select(x => P(x)).ToArray(), b.Select(x => P(x)).ToArray(), _isDegreeMode))));
                LcdModeHost.Children.Add(outBox);
                break;
            }
            case CasioMode.Statistics:
            {
                var dataBox = MakeLcdBox("5, 7, 8, 8, 9, 10", 220);
                var row = new WrapPanel(); row.Children.Add(MakeLcdLabel("Dãy số:")); row.Children.Add(dataBox);
                row.Children.Add(MakeLcdBtn("Thống kê 1 biến", () =>
                {
                    var nums = dataBox.Text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? (double?)v : null)
                        .Where(v => v.HasValue).Select(v => v!.Value).ToList();
                    SetOut(CasioClassWizEngine.ComputeStatistics1Var(nums));
                }));
                LcdModeHost.Children.Add(row); LcdModeHost.Children.Add(outBox);
                break;
            }
            case CasioMode.Distribution:
            {
                var x = MakeLcdBox("0", 40); var mu = MakeLcdBox("0", 40); var sig = MakeLcdBox("1", 40);
                var r = new WrapPanel(); r.Children.Add(MakeLcdLabel("x=")); r.Children.Add(x); r.Children.Add(MakeLcdLabel("μ=")); r.Children.Add(mu); r.Children.Add(MakeLcdLabel("σ=")); r.Children.Add(sig);
                var ops = new WrapPanel();
                ops.Children.Add(MakeLcdBtn("Normal PD", () => SetOut($"f(x) = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.NormalPdf(P(x), P(mu), Math.Max(1e-6, P(sig, 1))))}")));
                ops.Children.Add(MakeLcdBtn("Normal CD", () => SetOut($"P(X≤x) = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.NormalCdf(P(x), P(mu), Math.Max(1e-6, P(sig, 1))))}")));
                ops.Children.Add(MakeLcdBtn("Binom(x;n=μ,p=σ)", () => { try { SetOut($"P = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.BinomialPm((int)P(x), (int)P(mu), P(sig, 0.5)))}"); } catch (Exception ex) { SetOut(ex.Message); } }));
                LcdModeHost.Children.Add(r); LcdModeHost.Children.Add(ops); LcdModeHost.Children.Add(outBox);
                break;
            }
            case CasioMode.Table:
            {
                var fx = MakeLcdBox("x^2 - 2x", 110); var gx = MakeLcdBox("", 80);
                var s = MakeLcdBox("-2", 36); var e = MakeLcdBox("4", 36); var st = MakeLcdBox("1", 36);
                var r1 = new WrapPanel(); r1.Children.Add(MakeLcdLabel("f=")); r1.Children.Add(fx); r1.Children.Add(MakeLcdLabel("g=")); r1.Children.Add(gx);
                var r2 = new WrapPanel(); r2.Children.Add(MakeLcdLabel("Từ")); r2.Children.Add(s); r2.Children.Add(MakeLcdLabel("đến")); r2.Children.Add(e); r2.Children.Add(MakeLcdLabel("bước")); r2.Children.Add(st);
                r2.Children.Add(MakeLcdBtn("Lập bảng", () => SetOut(CasioClassWizEngine.BuildTable(fx.Text, gx.Text, P(s), P(e), P(st, 1), _isDegreeMode))));
                LcdModeHost.Children.Add(r1); LcdModeHost.Children.Add(r2); LcdModeHost.Children.Add(outBox);
                break;
            }
            case CasioMode.Equation:
            {
                var kind = new ComboBox { FontSize = 10.5, Margin = new Thickness(2) };
                kind.Items.Add("PT bậc 2: ax²+bx+c=0");
                kind.Items.Add("PT bậc 3: ax³+bx²+cx+d=0");
                kind.Items.Add("Hệ 2 ẩn (a₁,b₁,c₁; a₂,b₂,c₂)");
                kind.SelectedIndex = 0;
                var coeffs = MakeLcdBox("1, -5, 6", 160);
                var row = new WrapPanel(); row.Children.Add(coeffs);
                row.Children.Add(MakeLcdBtn("Giải", () =>
                {
                    var ns = coeffs.Text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(t => double.TryParse(t.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0).ToArray();
                    try
                    {
                        if (kind.SelectedIndex == 0 && ns.Length >= 3) SetOut(CasioClassWizEngine.SolveQuadratic(ns[0], ns[1], ns[2]));
                        else if (kind.SelectedIndex == 1 && ns.Length >= 4) SetOut(CasioClassWizEngine.SolveCubic(ns[0], ns[1], ns[2], ns[3]));
                        else if (kind.SelectedIndex == 2 && ns.Length >= 6)
                        {
                            var sol = CasioClassWizEngine.SolveLinearSystem(new[,] { { ns[0], ns[1] }, { ns[3], ns[4] } }, new[] { ns[2], ns[5] });
                            SetOut($"x = {CasioMathEvaluator.FormatResult(sol[0])}  ({CasioClassWizEngine.ToFractionString(sol[0])})\ny = {CasioMathEvaluator.FormatResult(sol[1])}  ({CasioClassWizEngine.ToFractionString(sol[1])})");
                        }
                        else SetOut("Nhập đủ hệ số cách nhau dấu phẩy.");
                    }
                    catch (Exception ex) { SetOut(ex.Message); }
                }));
                kind.SelectionChanged += (_, _) =>
                {
                    coeffs.Text = kind.SelectedIndex switch { 1 => "1, -6, 11, -6", 2 => "1, 1, 5, 2, -1, 1", _ => "1, -5, 6" };
                };
                LcdModeHost.Children.Add(kind); LcdModeHost.Children.Add(row); LcdModeHost.Children.Add(outBox);
                break;
            }
            case CasioMode.Inequality:
            {
                var a = MakeLcdBox("1", 38); var b = MakeLcdBox("-3", 38); var c = MakeLcdBox("2", 38);
                var op = new ComboBox { FontSize = 11, Width = 44, Margin = new Thickness(2) };
                foreach (var s in new[] { ">", "≥", "<", "≤" }) op.Items.Add(s);
                op.SelectedIndex = 0;
                var row = new WrapPanel(); row.Children.Add(a); row.Children.Add(MakeLcdLabel("x²+")); row.Children.Add(b); row.Children.Add(MakeLcdLabel("x+")); row.Children.Add(c); row.Children.Add(op); row.Children.Add(MakeLcdLabel("0"));
                LcdModeHost.Children.Add(row);
                LcdModeHost.Children.Add(MakeLcdBtn("Giải bất PT", () => SetOut(CasioClassWizEngine.SolveQuadraticInequality(P(a), P(b), P(c), op.SelectedItem?.ToString() ?? ">"))));
                LcdModeHost.Children.Add(outBox);
                break;
            }
            case CasioMode.Ratio:
            {
                var a = MakeLcdBox("3", 44); var b = MakeLcdBox("4", 44); var d = MakeLcdBox("20", 44);
                var row = new WrapPanel(); row.Children.Add(a); row.Children.Add(MakeLcdLabel(":")); row.Children.Add(b); row.Children.Add(MakeLcdLabel("= X :")); row.Children.Add(d);
                LcdModeHost.Children.Add(row);
                LcdModeHost.Children.Add(MakeLcdBtn("Tìm X", () => { try { SetOut(CasioClassWizEngine.SolveRatio(P(a), P(b), P(d))); } catch (Exception ex) { SetOut(ex.Message); } }));
                LcdModeHost.Children.Add(outBox);
                break;
            }
            case CasioMode.Verify:
            {
                var fx = MakeLcdBox("x^2", 120); var p1 = MakeLcdBox("0", 38); var p2 = MakeLcdBox("3", 38);
                var r1 = new WrapPanel(); r1.Children.Add(MakeLcdLabel("f(x)=")); r1.Children.Add(fx);
                var r2 = new WrapPanel(); r2.Children.Add(MakeLcdLabel("a/x₀=")); r2.Children.Add(p1); r2.Children.Add(MakeLcdLabel("b=")); r2.Children.Add(p2);
                var ops = new WrapPanel();
                ops.Children.Add(MakeLcdBtn("∫ₐᵇ", () => { try { double v = CasioClassWizEngine.DefiniteIntegral(fx.Text, P(p1), P(p2), _isDegreeMode); SetOut($"∫ = {CasioMathEvaluator.FormatResult(v)} ({CasioClassWizEngine.ToFractionString(v)})"); } catch (Exception ex) { SetOut(ex.Message); } }));
                ops.Children.Add(MakeLcdBtn("d/dx|x₀", () => { try { SetOut($"f'({P(p1)}) = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.Derivative(fx.Text, P(p1), _isDegreeMode))}"); } catch (Exception ex) { SetOut(ex.Message); } }));
                ops.Children.Add(MakeLcdBtn("Σₐᵇ", () => { try { SetOut($"Σ = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.Summation(fx.Text, (int)P(p1), (int)P(p2), _isDegreeMode))}"); } catch (Exception ex) { SetOut(ex.Message); } }));
                ops.Children.Add(MakeLcdBtn("SOLVE", () => { try { SetOut($"x = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.SolveRoot(fx.Text, P(p1), _isDegreeMode))}"); } catch (Exception ex) { SetOut(ex.Message); } }));
                LcdModeHost.Children.Add(r1); LcdModeHost.Children.Add(r2); LcdModeHost.Children.Add(ops); LcdModeHost.Children.Add(outBox);
                break;
            }
        }
    }

    #endregion
}
