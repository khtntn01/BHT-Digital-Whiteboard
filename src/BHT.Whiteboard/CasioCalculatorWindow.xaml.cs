using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BHT.AI.Recognition;

namespace BHT.Whiteboard;

public partial class CasioCalculatorWindow : Window
{
    private sealed record MenuItemDef(CasioMode Mode, int Index, string Icon, string Title, string ShortCode, bool OpenSpreadsheet = false);

    private static readonly MenuItemDef[] MenuItems =
    {
        new(CasioMode.Calculate,    1, "÷×\n+−",   "1: Calculate (Tính toán)",      "COMP"),
        new(CasioMode.Complex,      2, "i ∠",      "2: Complex (Số phức)",          "CMPLX"),
        new(CasioMode.BaseN,        3, "2 8\n10 16", "3: Base-N (Hệ cơ số)",        "BASE"),
        new(CasioMode.Matrix,       4, "[∷]",      "4: Matrix (Ma trận 2x2, 3x3)",  "MAT"),
        new(CasioMode.Vector,       5, "↗↙",       "5: Vector (Véctơ 2D/3D)",       "VCT"),
        new(CasioMode.Statistics,   6, "▊▋▌",      "6: Statistics (1 & 2 biến)",    "STAT"),
        new(CasioMode.Distribution, 7, "⩀",        "7: Distribution (Phân phối)",   "DIST"),
        new(CasioMode.Verify,       8, "⊞ A1",     "8: Spreadsheet (Bảng tính)",    "SPREAD", true),
        new(CasioMode.Table,        9, "f(x)",     "9: Table (Bảng giá trị)",       "TABLE"),
        new(CasioMode.Equation,    10, "x=y",      "A: Equation (PT 2-4, Hệ 2-4)",  "EQN"),
        new(CasioMode.Inequality,  11, "x>0",      "B: Inequality (BPT bậc 2-3)",   "INEQ"),
        new(CasioMode.Ratio,       12, "a:b",      "C: Ratio (Tỉ lệ thức)",         "RATIO")
    };

    private readonly Action<string>? _onPasteToBoard;
    private readonly Dictionary<string, double> _vars = new(StringComparer.OrdinalIgnoreCase)
    {
        ["A"] = 0, ["B"] = 0, ["C"] = 0, ["D"] = 0, ["E"] = 0, ["F"] = 0, ["X"] = 0, ["Y"] = 0, ["M"] = 0
    };
    private readonly List<(string Expr, double Val, string Display)> _history = new();

    private int _historyCursor = -1;
    private bool _shift;
    private bool _alpha;
    private bool _stoPending;
    private bool _isDegreeMode = true;
    private int _sdCycle; // 0=decimal, 1=improper frac, 2=mixed frac, 3=DMS, 4=ENG
    private double _lastAns;
    private double _preAns;
    private string _lastModeOutput = string.Empty;
    private bool _inMenuGrid;
    private CasioMode _currentMode = CasioMode.Calculate;

    public CasioCalculatorWindow(Action<string>? onPasteToBoard = null)
    {
        InitializeComponent();
        _onPasteToBoard = onPasteToBoard;
        BuildMenuGrid();
        Loaded += (_, _) =>
        {
            DockToOwnerRight();
            TxtExpression.Focus();
            UpdateStatusBar();
        };
    }

    public void DockToOwnerRight()
    {
        if (Owner == null) return;
        double ownerRight = Owner.WindowState == WindowState.Maximized
            ? SystemParameters.WorkArea.Right
            : Owner.Left + Owner.Width;
        double ownerTop = Owner.WindowState == WindowState.Maximized
            ? SystemParameters.WorkArea.Top + 72
            : Owner.Top + 78;

        Left = Math.Max(16, ownerRight - Width - 22);
        Top = Math.Max(16, ownerTop);
    }

    private void Chrome_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Hide();
    private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void BtnShift_Click(object sender, RoutedEventArgs e)
    {
        _shift = !_shift;
        if (_shift) _alpha = false;
        UpdateStatusBar();
    }

    private void BtnAlpha_Click(object sender, RoutedEventArgs e)
    {
        _alpha = !_alpha;
        if (_alpha) _shift = false;
        UpdateStatusBar();
    }

    private void BtnAngleMode_Click(object sender, RoutedEventArgs e)
    {
        _isDegreeMode = !_isDegreeMode;
        UpdateStatusBar();
        if (!_inMenuGrid && _currentMode == CasioMode.Calculate && !string.IsNullOrWhiteSpace(TxtExpression.Text))
            EvaluateCalculateExpression();
    }

    private void UpdateStatusBar()
    {
        IndShift.Visibility = _shift ? Visibility.Visible : Visibility.Collapsed;
        IndAlpha.Visibility = _alpha ? Visibility.Visible : Visibility.Collapsed;
        IndSto.Visibility = _stoPending ? Visibility.Visible : Visibility.Collapsed;
        IndMem.Visibility = Math.Abs(_vars["M"]) > 1e-12 ? Visibility.Visible : Visibility.Collapsed;
        BtnAngleMode.Content = _isDegreeMode ? "D" : "R";

        string nonZeroVars = string.Join(" ", _vars
            .Where(kv => Math.Abs(kv.Value) > 1e-12)
            .Select(kv => $"{kv.Key}={CasioMathEvaluator.FormatResult(kv.Value)}"));
        TxtVarsFooter.Text = $"Ans={CasioMathEvaluator.FormatResult(_lastAns)}" +
                             (string.IsNullOrEmpty(nonZeroVars) ? " | M=0 | SHIFT/ALPHA/OPTN" : $" | {nonZeroVars}");
    }

    private void ClearModifiers()
    {
        _shift = false;
        _alpha = false;
        UpdateStatusBar();
    }

    private void InsertToken(string token)
    {
        _stoPending = false;
        if (_currentMode != CasioMode.Calculate || LcdModeView.Visibility == Visibility.Visible)
            EnterMenuItem(MenuItems[0]);

        int caret = TxtExpression.CaretIndex;
        string txt = TxtExpression.Text ?? string.Empty;
        TxtExpression.Text = txt.Insert(caret, token);
        TxtExpression.CaretIndex = caret + token.Length;
        TxtExpression.Focus();
    }

    private void BuildMenuGrid()
    {
        MenuGridPanel.Children.Clear();
        foreach (var item in MenuItems)
        {
            var btn = new Button
            {
                Margin = new Thickness(2),
                Padding = new Thickness(3),
                Background = new SolidColorBrush(Color.FromRgb(203, 213, 194)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Tag = item
            };
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = item.Icon,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black,
                TextAlignment = TextAlignment.Center
            });
            stack.Children.Add(new TextBlock
            {
                Text = item.ShortCode,
                FontSize = 8.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            btn.Content = stack;
            btn.MouseEnter += (_, _) => TxtMenuSelectionName.Text = item.Title;
            btn.Click += (_, _) => EnterMenuItem(item);
            MenuGridPanel.Children.Add(btn);
        }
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
            TxtModeBadge.Text = "MENU";
        }
        else
        {
            EnterMenuItem(MenuItems[0]);
        }
    }

    private void BtnOnReset_Click(object sender, RoutedEventArgs e)
    {
        ClearModifiers();
        _stoPending = false;
        EnterMenuItem(MenuItems[0]);
    }

    private void EnterMenuItem(MenuItemDef item)
    {
        _inMenuGrid = false;
        _currentMode = item.Mode;
        TxtModeBadge.Text = item.ShortCode;

        LcdMenuView.Visibility = Visibility.Collapsed;
        if (item.Mode == CasioMode.Calculate)
        {
            LcdModeView.Visibility = Visibility.Collapsed;
            LcdCalcView.Visibility = Visibility.Visible;
            TxtExpression.Focus();
        }
        else
        {
            LcdCalcView.Visibility = Visibility.Collapsed;
            LcdModeView.Visibility = Visibility.Visible;
            BuildModePanel(item.Mode, item.OpenSpreadsheet);
        }
    }

    private void ShowSubPanel(string badge, Action<StackPanel> builder)
    {
        _inMenuGrid = false;
        TxtModeBadge.Text = badge;
        LcdMenuView.Visibility = Visibility.Collapsed;
        LcdCalcView.Visibility = Visibility.Collapsed;
        LcdModeView.Visibility = Visibility.Visible;
        ModePanelHost.Children.Clear();

        var headerBack = CasioCalculatorModesHelper.Row(
            CasioCalculatorModesHelper.MiniChip("← Quay lại màn hình tính", (_, _) => EnterMenuItem(MenuItems[0])));
        ModePanelHost.Children.Add(headerBack);
        builder(ModePanelHost);
    }

    private void BuildModePanel(CasioMode mode, bool spreadsheet)
    {
        ModePanelHost.Children.Clear();
        Action<string> onOut = text =>
        {
            _lastModeOutput = text;
            TxtResult.Text = text.Split('\n')[0];
        };

        if (spreadsheet)
        {
            CasioCalculatorModesHelper.BuildSpreadsheetPanel(ModePanelHost, _isDegreeMode, onOut);
            return;
        }

        switch (mode)
        {
            case CasioMode.Complex: CasioCalculatorModesHelper.BuildComplexPanel(ModePanelHost, _isDegreeMode, onOut); break;
            case CasioMode.BaseN: CasioCalculatorModesHelper.BuildBaseNPanel(ModePanelHost, onOut); break;
            case CasioMode.Matrix: CasioCalculatorModesHelper.BuildMatrixPanel(ModePanelHost, onOut); break;
            case CasioMode.Vector: CasioCalculatorModesHelper.BuildVectorPanel(ModePanelHost, _isDegreeMode, onOut); break;
            case CasioMode.Statistics: CasioCalculatorModesHelper.BuildStatisticsPanel(ModePanelHost, onOut); break;
            case CasioMode.Distribution: CasioCalculatorModesHelper.BuildDistributionPanel(ModePanelHost, onOut); break;
            case CasioMode.Table: CasioCalculatorModesHelper.BuildTablePanel(ModePanelHost, _isDegreeMode, onOut); break;
            case CasioMode.Equation: CasioCalculatorModesHelper.BuildEquationPanel(ModePanelHost, onOut); break;
            case CasioMode.Inequality: CasioCalculatorModesHelper.BuildInequalityPanel(ModePanelHost, onOut); break;
            case CasioMode.Ratio: CasioCalculatorModesHelper.BuildRatioPanel(ModePanelHost, onOut); break;
        }
    }

    private void BtnOptn_Click(object sender, RoutedEventArgs e)
    {
        ClearModifiers();
        ShowSubPanel("OPTN", root =>
        {
            root.Children.Add(CasioCalculatorModesHelper.Header("OPTN — Lệnh mở rộng fx-580VN X"));
            root.Children.Add(CasioCalculatorModesHelper.Lbl("1. Hàm Hyperbolic (chèn vào màn hình tính):"));
            root.Children.Add(CasioCalculatorModesHelper.Row(
                CasioCalculatorModesHelper.MiniChip("sinh(", (_, _) => InsertToken("sinh(")),
                CasioCalculatorModesHelper.MiniChip("cosh(", (_, _) => InsertToken("cosh(")),
                CasioCalculatorModesHelper.MiniChip("tanh(", (_, _) => InsertToken("tanh(")),
                CasioCalculatorModesHelper.MiniChip("asinh(", (_, _) => InsertToken("asinh(")),
                CasioCalculatorModesHelper.MiniChip("acosh(", (_, _) => InsertToken("acosh(")),
                CasioCalculatorModesHelper.MiniChip("atanh(", (_, _) => InsertToken("atanh("))));

            root.Children.Add(CasioCalculatorModesHelper.Lbl("2. Công cụ nhanh:"));
            root.Children.Add(CasioCalculatorModesHelper.Row(
                CasioCalculatorModesHelper.ActionBtn("✓ Verify (Đúng/Sai)", (_, _) => OpenVerifyPanel()),
                CasioCalculatorModesHelper.ActionBtn("∫ d/dx Σ SOLVE", (_, _) => OpenCalculusPanel()),
                CasioCalculatorModesHelper.ActionBtn("CONST Vật lý", (_, _) => OpenConstantsPanel()),
                CasioCalculatorModesHelper.ActionBtn("CONV Đổi đơn vị", (_, _) => OpenConversionsPanel())));

            root.Children.Add(CasioCalculatorModesHelper.Lbl("3. Định dạng Ans hiện tại:"));
            root.Children.Add(CasioCalculatorModesHelper.Row(
                CasioCalculatorModesHelper.MiniChip("Hỗn số (a b/c)", (_, _) =>
                {
                    EnterMenuItem(MenuItems[0]);
                    TxtResult.Text = CasioClassWizExtended.ToMixedFractionString(_lastAns);
                    TxtCalcHint.Text = "Mixed fraction (a b/c)";
                }),
                CasioCalculatorModesHelper.MiniChip("Phân số (d/c)", (_, _) =>
                {
                    EnterMenuItem(MenuItems[0]);
                    TxtResult.Text = CasioClassWizEngine.ToFractionString(_lastAns);
                    TxtCalcHint.Text = "Improper fraction (d/c)";
                }),
                CasioCalculatorModesHelper.MiniChip("Độ ° ' \"", (_, _) =>
                {
                    EnterMenuItem(MenuItems[0]);
                    TxtResult.Text = CasioClassWizEngine.ToDmsString(_lastAns);
                    TxtCalcHint.Text = "DMS";
                }),
                CasioCalculatorModesHelper.MiniChip("Kỹ thuật (ENG)", (_, _) =>
                {
                    EnterMenuItem(MenuItems[0]);
                    TxtResult.Text = CasioClassWizExtended.ToEngineeringString(_lastAns);
                    TxtCalcHint.Text = "Engineering notation";
                })));
        });
    }

    private void OpenVerifyPanel() => ShowSubPanel("VERIFY", root =>
        CasioCalculatorModesHelper.BuildVerifyPanel(root, _isDegreeMode, _lastAns, _vars, s => _lastModeOutput = s));

    private void OpenCalculusPanel() => ShowSubPanel("CALC+", root =>
        CasioCalculatorModesHelper.BuildCalculusPanel(root, _isDegreeMode, s => _lastModeOutput = s));

    private void OpenConstantsPanel() => ShowSubPanel("CONST", root =>
    {
        root.Children.Add(CasioCalculatorModesHelper.Header("CONST 01–20: Hằng số Vật lý & Hóa học"));
        var wrap = new WrapPanel();
        foreach (var c in CasioClassWizExtended.PhysicsConstants)
        {
            var btn = new Button
            {
                Content = $"{c.Code:00}: {c.Symbol} ({c.Unit})",
                Margin = new Thickness(0, 2, 4, 2),
                Padding = new Thickness(6, 3, 6, 3),
                FontSize = 10,
                Background = Brushes.White,
                BorderBrush = Brushes.SlateGray,
                ToolTip = $"{c.Name} = {c.Value:G8} {c.Unit}"
            };
            btn.Click += (_, _) =>
            {
                InsertToken(c.Value.ToString("G10", System.Globalization.CultureInfo.InvariantCulture));
                TxtCalcHint.Text = $"{c.Symbol}: {c.Name} ({c.Unit})";
            };
            wrap.Children.Add(btn);
        }
        root.Children.Add(wrap);
    });

    private void OpenConversionsPanel() => ShowSubPanel("CONV", root =>
    {
        root.Children.Add(CasioCalculatorModesHelper.Header("CONV 01–18: Chuyển đổi đơn vị"));
        var inp = CasioCalculatorModesHelper.Box(CasioMathEvaluator.FormatResult(_lastAns), 85);
        var outTb = CasioCalculatorModesHelper.OutputBox();
        root.Children.Add(CasioCalculatorModesHelper.Row(CasioCalculatorModesHelper.Lbl("Giá trị nguồn:"), inp));

        var wrap = new WrapPanel();
        foreach (var cv in CasioClassWizExtended.UnitConversions)
        {
            var btn = CasioCalculatorModesHelper.MiniChip(cv.Label, (_, _) =>
            {
                try
                {
                    double v = CasioCalculatorModesHelper.Num(inp);
                    double res = cv.Convert(v);
                    string line = $"{CasioMathEvaluator.FormatResult(v)} {cv.FromUnit} = {CasioMathEvaluator.FormatResult(res)} {cv.ToUnit}";
                    outTb.Text = line;
                    _lastAns = res;
                    _lastModeOutput = line;
                    UpdateStatusBar();
                }
                catch (Exception ex) { outTb.Text = ex.Message; }
            });
            wrap.Children.Add(btn);
        }
        root.Children.Add(wrap);
        root.Children.Add(outTb);
    });

    private void OpenResetPanel() => ShowSubPanel("RESET", root =>
    {
        root.Children.Add(CasioCalculatorModesHelper.Header("RESET — Khởi tạo lại dữ liệu máy tính"));
        root.Children.Add(CasioCalculatorModesHelper.Row(
            CasioCalculatorModesHelper.ActionBtn("Xóa biến nhớ (A–M = 0)", (_, _) =>
            {
                foreach (var k in _vars.Keys.ToList()) _vars[k] = 0;
                EnterMenuItem(MenuItems[0]);
                TxtCalcHint.Text = "Đã đặt lại A–F, X, Y, M = 0";
                UpdateStatusBar();
            }),
            CasioCalculatorModesHelper.ActionBtn("Xóa tất cả (Reset All)", (_, _) =>
            {
                foreach (var k in _vars.Keys.ToList()) _vars[k] = 0;
                _lastAns = 0; _preAns = 0;
                _history.Clear(); _historyCursor = -1;
                TxtExpression.Text = string.Empty;
                TxtResult.Text = "0";
                TxtCalcHint.Text = "Reset All complete";
                EnterMenuItem(MenuItems[0]);
                UpdateStatusBar();
            })));
    });

    private void BtnCalcSolve_Click(object sender, RoutedEventArgs e)
    {
        bool s = _shift, a = _alpha;
        ClearModifiers();
        if (a) { InsertToken("="); return; }

        if (s)
        {
            // SOLVE current expression (or open Solve panel)
            string expr = TxtExpression.Text.Trim();
            if (!string.IsNullOrEmpty(expr))
            {
                ShowSubPanel("SOLVE", root =>
                {
                    root.Children.Add(CasioCalculatorModesHelper.Header("SHIFT+CALC (SOLVE): Giải phương trình tìm X"));
                    var eqBox = CasioCalculatorModesHelper.Box(expr, 215);
                    var x0Box = CasioCalculatorModesHelper.Box("1", 60);
                    var outTb = CasioCalculatorModesHelper.OutputBox();
                    root.Children.Add(CasioCalculatorModesHelper.Row(CasioCalculatorModesHelper.Lbl("PT:"), eqBox));
                    root.Children.Add(CasioCalculatorModesHelper.Row(CasioCalculatorModesHelper.Lbl("Giá trị đầu x₀:"), x0Box));
                    root.Children.Add(CasioCalculatorModesHelper.ActionBtn("Giải SOLVE (=)", (_, _) =>
                    {
                        try
                        {
                            double x = CasioClassWizEngine.SolveRoot(eqBox.Text, CasioCalculatorModesHelper.Num(x0Box), _isDegreeMode);
                            _vars["X"] = x;
                            _lastAns = x;
                            string r = $"X = {CasioMathEvaluator.FormatResult(x)}   (L−R = 0)";
                            outTb.Text = r;
                            _lastModeOutput = r;
                            UpdateStatusBar();
                        }
                        catch (Exception ex) { outTb.Text = ex.Message; }
                    }));
                    root.Children.Add(outTb);
                });
                return;
            }
            OpenCalculusPanel();
            return;
        }

        // CALC: prompt variables used in expression (A..F,X,Y,M)
        string calcExpr = TxtExpression.Text.Trim();
        if (string.IsNullOrEmpty(calcExpr))
        {
            OpenCalculusPanel();
            return;
        }

        ShowSubPanel("CALC", root =>
        {
            root.Children.Add(CasioCalculatorModesHelper.Header($"CALC: Tính giá trị  {calcExpr}"));
            var inputs = new Dictionary<string, TextBox>(StringComparer.OrdinalIgnoreCase);
            foreach (var vName in new[] { "X", "Y", "A", "B", "C", "D", "E", "F", "M" })
            {
                if (Regex.IsMatch(calcExpr, $@"\b{vName}\b", RegexOptions.IgnoreCase) || vName == "X")
                {
                    var tb = CasioCalculatorModesHelper.Box(CasioMathEvaluator.FormatResult(_vars[vName]), 72);
                    inputs[vName] = tb;
                    root.Children.Add(CasioCalculatorModesHelper.Row(CasioCalculatorModesHelper.Lbl($"{vName} =", 32), tb));
                }
            }
            var outTb = CasioCalculatorModesHelper.OutputBox();
            root.Children.Add(CasioCalculatorModesHelper.ActionBtn("Tính CALC (=)", (_, _) =>
            {
                try
                {
                    foreach (var kv in inputs)
                        _vars[kv.Key] = CasioCalculatorModesHelper.Num(kv.Value);
                    double val = CasioMathEvaluator.Evaluate(calcExpr, _isDegreeMode, _lastAns, _vars);
                    _preAns = _lastAns;
                    _lastAns = val;
                    string r = $"Kết quả = {CasioMathEvaluator.FormatResult(val)}";
                    outTb.Text = r;
                    _lastModeOutput = r;
                    UpdateStatusBar();
                }
                catch (Exception ex) { outTb.Text = ex.Message; }
            }));
            root.Children.Add(outTb);
        });
    }

    private void BtnCalculusKey_Click(object sender, RoutedEventArgs e)
    {
        bool s = _shift, a = _alpha;
        ClearModifiers();
        if (a) InsertToken("sum(x, 1, 10)");
        else if (s) InsertToken("diff(x^2, 3)");
        else InsertToken("int(x^2, 0, 3)");
    }

    private void BtnVarXKey_Click(object sender, RoutedEventArgs e)
    {
        bool s = _shift, a = _alpha;
        ClearModifiers();
        if (s) { OpenVerifyPanel(); return; }
        InsertToken(a ? "x" : "x");
    }

    private void BtnSciKey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tag) return;
        bool s = _shift, a = _alpha;
        ClearModifiers();

        // Check if STO is active: STO + variable key A..F, X, Y, M!
        if (_stoPending)
        {
            string? varTarget = tag switch
            {
                "NEG_A" => "A",
                "DMS_B" => "B",
                "INV_C" => "C",
                "SIN_D" => "D",
                "COS_E" => "E",
                "TAN_F" => "F",
                "LPAREN_X" => "X",
                "RPAREN_Y" => "Y",
                "SD_M" => "M",
                _ => null
            };
            if (varTarget != null)
            {
                EvaluateIfDirty();
                _vars[varTarget] = _lastAns;
                _stoPending = false;
                TxtCalcHint.Text = $"Đã lưu {varTarget} ← {CasioMathEvaluator.FormatResult(_lastAns)}";
                UpdateStatusBar();
                return;
            }
            _stoPending = false;
            UpdateStatusBar();
        }

        switch (tag)
        {
            case "FRAC":
                if (s) { TxtResult.Text = CasioClassWizExtended.ToMixedFractionString(_lastAns); TxtCalcHint.Text = "d/c ⇔ a b/c"; }
                else InsertToken("/");
                break;
            case "SQRT":
                InsertToken(s ? "cbrt(" : "sqrt(");
                break;
            case "SQ":
                if (a) { EnterMenuItem(MenuItems[2]); break; }
                InsertToken(s ? "^3" : "^2");
                break;
            case "POW":
                if (a) { EnterMenuItem(MenuItems[2]); break; }
                InsertToken(s ? "root(" : "^");
                break;
            case "LOGB":
                if (a) { EnterMenuItem(MenuItems[2]); break; }
                InsertToken(s ? "10^(" : "log(");
                break;
            case "LN":
                if (a) { EnterMenuItem(MenuItems[2]); break; }
                InsertToken(s ? "exp(" : "ln(");
                break;
            case "NEG_A":
                if (a) InsertToken("A");
                else if (s) InsertToken("logb(");
                else InsertToken("-");
                break;
            case "DMS_B":
                if (a) { InsertToken("B"); break; }
                if (s)
                {
                    EvaluateIfDirty();
                    long iv = (long)Math.Round(_lastAns);
                    TxtResult.Text = CasioClassWizEngine.PrimeFactorize(iv);
                    TxtCalcHint.Text = $"FACT({iv})";
                    break;
                }
                EvaluateIfDirty();
                TxtResult.Text = CasioClassWizEngine.ToDmsString(_lastAns);
                TxtCalcHint.Text = "Độ ° Phút ' Giây \"";
                break;
            case "INV_C":
                if (a) InsertToken("C");
                else if (s) InsertToken("!");
                else InsertToken("^(-1)");
                break;
            case "SIN_D":
                InsertToken(a ? "D" : (s ? "asin(" : "sin("));
                break;
            case "COS_E":
                InsertToken(a ? "E" : (s ? "acos(" : "cos("));
                break;
            case "TAN_F":
                InsertToken(a ? "F" : (s ? "atan(" : "tan("));
                break;
            case "STO":
                if (s)
                {
                    // RECALL: show all stored variables in hint/panel
                    TxtCalcHint.Text = string.Join("  ", _vars.Select(kv => $"{kv.Key}={CasioMathEvaluator.FormatResult(kv.Value)}"));
                    EnterMenuItem(MenuItems[0]);
                }
                else
                {
                    _stoPending = !_stoPending;
                    TxtCalcHint.Text = _stoPending ? "Chọn phím A B C D E F X Y M để lưu biến..." : string.Empty;
                    UpdateStatusBar();
                }
                break;
            case "ENG_I":
                if (a) { EnterMenuItem(MenuItems[1]); break; }
                EvaluateIfDirty();
                TxtResult.Text = CasioClassWizExtended.ToEngineeringString(_lastAns);
                TxtCalcHint.Text = "ENG";
                break;
            case "LPAREN_X":
                InsertToken(a ? "X" : (s ? "abs(" : "("));
                break;
            case "RPAREN_Y":
                InsertToken(a ? "Y" : (s ? ", " : ")"));
                break;
            case "SD_M":
                if (a) { InsertToken("M"); break; }
                CycleSdDisplay(mixedPreferred: s);
                break;
            case "MPLUS":
                EvaluateIfDirty();
                _vars["M"] += s ? -_lastAns : _lastAns;
                TxtCalcHint.Text = $"M = {CasioMathEvaluator.FormatResult(_vars["M"])}";
                UpdateStatusBar();
                break;
        }
    }

    private void CycleSdDisplay(bool mixedPreferred)
    {
        if (_currentMode != CasioMode.Calculate) EnterMenuItem(MenuItems[0]);
        EvaluateIfDirty();
        if (mixedPreferred)
        {
            TxtResult.Text = CasioClassWizExtended.ToMixedFractionString(_lastAns);
            TxtCalcHint.Text = "a b/c";
            return;
        }

        _sdCycle = (_sdCycle + 1) % 3;
        switch (_sdCycle)
        {
            case 0:
                TxtResult.Text = CasioMathEvaluator.FormatResult(_lastAns);
                TxtCalcHint.Text = "Decimal";
                break;
            case 1:
                TxtResult.Text = CasioClassWizEngine.ToFractionString(_lastAns);
                TxtCalcHint.Text = "d/c Phân số";
                break;
            default:
                TxtResult.Text = CasioClassWizExtended.ToMixedFractionString(_lastAns);
                TxtCalcHint.Text = "a b/c Hỗn số";
                break;
        }
    }

    private void BtnNumKey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string digit) return;
        bool s = _shift, a = _alpha;
        ClearModifiers();

        // In Menu grid, pressing 1-9 selects the mode directly!
        if (_inMenuGrid && int.TryParse(digit, out int menuNum) && menuNum >= 1 && menuNum <= 9)
        {
            EnterMenuItem(MenuItems[menuNum - 1]);
            return;
        }

        if (s)
        {
            switch (digit)
            {
                case "7": OpenConstantsPanel(); return;
                case "8": OpenConversionsPanel(); return;
                case "9": OpenResetPanel(); return;
                case "0": InsertToken("rnd("); return;
                case ".": InsertToken("Ran#"); return;
            }
        }
        if (a && digit == ".")
        {
            InsertToken("ranint(1, 10)");
            return;
        }

        InsertToken(digit);
    }

    private void BtnOpKey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string op) return;
        bool s = _shift, a = _alpha;
        ClearModifiers();

        if (s)
        {
            string shifted = op switch
            {
                "*" => "npr(",
                "/" => "ncr(",
                "+" => "Pol(",
                "-" => "Rec(",
                _ => op
            };
            InsertToken(shifted);
            return;
        }
        if (a)
        {
            string alphaOp = op switch
            {
                "*" => "gcd(",
                "/" => "lcm(",
                "+" => "intg(",
                "-" => "rnd(",
                _ => op
            };
            InsertToken(alphaOp);
            return;
        }

        InsertToken(op);
    }

    private void BtnExp10_Click(object sender, RoutedEventArgs e)
    {
        bool s = _shift, a = _alpha;
        ClearModifiers();
        if (a) InsertToken("e");
        else if (s) InsertToken("π");
        else InsertToken("*10^");
    }

    private void BtnAns_Click(object sender, RoutedEventArgs e)
    {
        bool s = _shift, a = _alpha;
        ClearModifiers();
        if (s) InsertToken("%");
        else if (a) InsertToken("PreAns");
        else InsertToken("Ans");
    }

    private void BtnDel_Click(object sender, RoutedEventArgs e)
    {
        ClearModifiers();
        if (_currentMode != CasioMode.Calculate || LcdCalcView.Visibility != Visibility.Visible) return;
        int caret = TxtExpression.CaretIndex;
        string txt = TxtExpression.Text ?? string.Empty;
        if (caret > 0 && txt.Length > 0)
        {
            TxtExpression.Text = txt.Remove(caret - 1, 1);
            TxtExpression.CaretIndex = caret - 1;
        }
        TxtExpression.Focus();
    }

    private void BtnAc_Click(object sender, RoutedEventArgs e)
    {
        ClearModifiers();
        _stoPending = false;
        EnterMenuItem(MenuItems[0]);
        TxtExpression.Text = string.Empty;
        TxtResult.Text = "0";
        TxtCalcHint.Text = string.Empty;
        TxtExpression.Focus();
    }

    private void BtnDpad_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string dir) return;
        if (_currentMode != CasioMode.Calculate || LcdCalcView.Visibility != Visibility.Visible) return;

        switch (dir)
        {
            case "Left":
                if (TxtExpression.CaretIndex > 0) TxtExpression.CaretIndex--;
                break;
            case "Right":
                if (TxtExpression.CaretIndex < TxtExpression.Text.Length) TxtExpression.CaretIndex++;
                break;
            case "Up" when _history.Count > 0:
                _historyCursor = _historyCursor < 0 ? _history.Count - 1 : Math.Max(0, _historyCursor - 1);
                ApplyHistoryItem(_history[_historyCursor]);
                break;
            case "Down" when _history.Count > 0:
                if (_historyCursor >= 0 && _historyCursor < _history.Count - 1)
                {
                    _historyCursor++;
                    ApplyHistoryItem(_history[_historyCursor]);
                }
                else
                {
                    _historyCursor = -1;
                }
                break;
        }
        TxtExpression.Focus();
    }

    private void ApplyHistoryItem((string Expr, double Val, string Display) item)
    {
        TxtExpression.Text = item.Expr;
        TxtResult.Text = item.Display;
        TxtExpression.CaretIndex = TxtExpression.Text.Length;
    }

    private void TxtExpression_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            EvaluateCalculateExpression();
        }
    }

    private void BtnEquals_Click(object sender, RoutedEventArgs e)
    {
        bool s = _shift;
        ClearModifiers();
        if (_currentMode == CasioMode.Calculate && LcdCalcView.Visibility == Visibility.Visible)
        {
            EvaluateCalculateExpression(forceDecimal: s);
        }
    }

    private void EvaluateIfDirty()
    {
        if (_currentMode == CasioMode.Calculate && !string.IsNullOrWhiteSpace(TxtExpression.Text))
            EvaluateCalculateExpression();
    }

    private void EvaluateCalculateExpression(bool forceDecimal = false)
    {
        string raw = TxtExpression.Text.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            TxtResult.Text = CasioMathEvaluator.FormatResult(_lastAns);
            return;
        }

        try
        {
            // Special top-level Pol(x,y) or Rec(r,theta) to display BOTH outputs and store X & Y like real fx-580VN X!
            var polMatch = Regex.Match(raw, @"^Pol\s*\(([^,;]+)[,;]([^)]+)\)$", RegexOptions.IgnoreCase);
            if (polMatch.Success)
            {
                double x = CasioMathEvaluator.Evaluate(polMatch.Groups[1].Value, _isDegreeMode, _lastAns, _vars);
                double y = CasioMathEvaluator.Evaluate(polMatch.Groups[2].Value, _isDegreeMode, _lastAns, _vars);
                var (r, theta, rep) = CasioClassWizExtended.ComputePol(x, y, _isDegreeMode);
                _preAns = _lastAns; _lastAns = r;
                _vars["X"] = r; _vars["Y"] = theta;
                TxtResult.Text = rep;
                TxtCalcHint.Text = "X = r,  Y = θ";
                RecordHistory(raw, r, rep);
                UpdateStatusBar();
                return;
            }

            var recMatch = Regex.Match(raw, @"^Rec\s*\(([^,;]+)[,;]([^)]+)\)$", RegexOptions.IgnoreCase);
            if (recMatch.Success)
            {
                double rVal = CasioMathEvaluator.Evaluate(recMatch.Groups[1].Value, _isDegreeMode, _lastAns, _vars);
                double th = CasioMathEvaluator.Evaluate(recMatch.Groups[2].Value, _isDegreeMode, _lastAns, _vars);
                var (x, y, rep) = CasioClassWizExtended.ComputeRec(rVal, th, _isDegreeMode);
                _preAns = _lastAns; _lastAns = x;
                _vars["X"] = x; _vars["Y"] = y;
                TxtResult.Text = rep;
                TxtCalcHint.Text = "X, Y đã lưu vào bộ nhớ";
                RecordHistory(raw, x, rep);
                UpdateStatusBar();
                return;
            }

            double val = CasioMathEvaluator.Evaluate(raw, _isDegreeMode, _lastAns, _vars);
            _preAns = _lastAns;
            _lastAns = val;
            _sdCycle = 0;

            string formatted = CasioMathEvaluator.FormatResult(val);
            TxtResult.Text = formatted;
            if (!forceDecimal && Math.Abs(val - Math.Round(val)) > 1e-10)
            {
                string frac = CasioClassWizEngine.ToFractionString(val);
                TxtCalcHint.Text = frac.Contains('/') ? $"Phân số: {frac} (bấm S⇔D)" : string.Empty;
            }
            else
            {
                TxtCalcHint.Text = string.Empty;
            }

            RecordHistory(raw, val, formatted);
            UpdateStatusBar();
        }
        catch (Exception ex)
        {
            TxtResult.Text = ex.Message.Contains("Math ERROR") ? "Math ERROR" : "Syntax ERROR";
            TxtCalcHint.Text = ex.Message;
        }
    }

    private void RecordHistory(string expr, double val, string display)
    {
        _history.Add((expr, val, display));
        if (_history.Count > 30) _history.RemoveAt(0);
        _historyCursor = -1;
    }

    private void BtnPasteResult_Click(object sender, RoutedEventArgs e)
    {
        string content = (_currentMode == CasioMode.Calculate && LcdCalcView.Visibility == Visibility.Visible)
            ? (!string.IsNullOrWhiteSpace(TxtExpression.Text) ? $"{TxtExpression.Text} = {TxtResult.Text}" : TxtResult.Text)
            : (!string.IsNullOrEmpty(_lastModeOutput) ? _lastModeOutput : TxtResult.Text);

        if (!string.IsNullOrWhiteSpace(content))
            _onPasteToBoard?.Invoke(content);
    }
}
