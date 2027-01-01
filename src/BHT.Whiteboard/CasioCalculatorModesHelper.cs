using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BHT.AI.Recognition;

namespace BHT.Whiteboard;

internal static class CasioCalculatorModesHelper
{
    private static readonly SolidColorBrush InputBg = new(Color.FromRgb(248, 250, 252));
    private static readonly SolidColorBrush InputBorder = new(Color.FromRgb(100, 116, 139));
    private static readonly SolidColorBrush TextDark = new(Color.FromRgb(15, 23, 42));
    private static readonly SolidColorBrush LabelDark = new(Color.FromRgb(30, 41, 59));
    private static readonly SolidColorBrush AccentBtnBg = new(Color.FromRgb(30, 64, 175));
    private static readonly SolidColorBrush ResultBg = new(Color.FromRgb(226, 236, 219));

    internal static TextBlock Header(string text) => new()
    {
        Text = text,
        FontWeight = FontWeights.Bold,
        FontSize = 11.5,
        Foreground = TextDark,
        Margin = new Thickness(0, 0, 0, 4)
    };

    internal static TextBox Box(string initial, double width = 64, string tooltip = "") => new()
    {
        Text = initial,
        Width = width,
        FontFamily = new FontFamily("Consolas"),
        FontSize = 11.5,
        Padding = new Thickness(4, 2, 4, 2),
        Background = InputBg,
        BorderBrush = InputBorder,
        Foreground = TextDark,
        Margin = new Thickness(0, 1, 3, 1),
        ToolTip = string.IsNullOrEmpty(tooltip) ? null : tooltip
    };

    internal static Button ActionBtn(string label, RoutedEventHandler onClick)
    {
        var b = new Button
        {
            Content = label,
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 4, 4, 2),
            Background = AccentBtnBg,
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        b.Click += onClick;
        return b;
    }

    internal static Button MiniChip(string label, RoutedEventHandler onClick)
    {
        var b = new Button
        {
            Content = label,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 2, 3, 2),
            Background = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
            Foreground = TextDark,
            BorderThickness = new Thickness(1),
            BorderBrush = InputBorder,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        b.Click += onClick;
        return b;
    }

    internal static TextBlock OutputBox() => new()
    {
        Text = "Nhập số liệu rồi nhấn nút tính.",
        FontFamily = new FontFamily("Consolas"),
        FontSize = 11,
        Foreground = TextDark,
        Background = ResultBg,
        Padding = new Thickness(6, 5, 6, 5),
        Margin = new Thickness(0, 4, 0, 2),
        TextWrapping = TextWrapping.Wrap
    };

    internal static StackPanel Row(params UIElement[] items)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
        foreach (var it in items) sp.Children.Add(it);
        return sp;
    }

    internal static TextBlock Lbl(string text, double width = double.NaN) => new()
    {
        Text = text,
        Width = width,
        FontSize = 11,
        FontWeight = FontWeights.SemiBold,
        Foreground = LabelDark,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 4, 0)
    };

    internal static double Num(TextBox tb)
    {
        string s = tb.Text.Trim().Replace(',', '.');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            ? v
            : CasioMathEvaluator.Evaluate(s, true, 0);
    }

    internal static int IntNum(TextBox tb) => (int)Math.Round(Num(tb));

    internal static List<double> ParseNumberList(string raw)
    {
        var list = new List<double>();
        var parts = raw.Split(new[] { ';', ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in parts)
        {
            string s = p.Trim().Replace(',', '.');
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                list.Add(v);
        }
        return list;
    }

    internal static void BuildComplexPanel(StackPanel root, bool isDeg, Action<string> updateOut)
    {
        root.Children.Add(Header("2: Số phức (z = a + bi)"));
        var a1 = Box("3", 48); var b1 = Box("4", 48);
        var a2 = Box("1", 48); var b2 = Box("-2", 48);
        var opCmb = new ComboBox { Width = 54, FontSize = 11, Margin = new Thickness(0, 1, 4, 1) };
        foreach (var op in new[] { "+", "-", "×", "÷" }) opCmb.Items.Add(op);
        opCmb.SelectedIndex = 0;

        var outTb = OutputBox();
        root.Children.Add(Row(Lbl("z₁:"), a1, Lbl("+"), b1, Lbl("i")));
        root.Children.Add(Row(Lbl("z₂:"), a2, Lbl("+"), b2, Lbl("i"), opCmb));
        root.Children.Add(Row(
            ActionBtn("Tính z₁ op z₂", (_, _) =>
            {
                try
                {
                    string rep = CasioClassWizEngine.ComputeComplexReport(Num(a1), Num(b1), Num(a2), Num(b2), opCmb.SelectedItem?.ToString() ?? "+", isDeg);
                    outTb.Text = rep;
                    updateOut(rep);
                }
                catch (Exception ex) { outTb.Text = ex.Message; }
            }),
            MiniChip("z₁²", (_, _) =>
            {
                try
                {
                    string rep = CasioClassWizEngine.ComputeComplexReport(Num(a1), Num(b1), Num(a1), Num(b1), "×", isDeg);
                    outTb.Text = rep;
                    updateOut(rep);
                }
                catch (Exception ex) { outTb.Text = ex.Message; }
            })));
        root.Children.Add(outTb);
    }

    internal static void BuildBaseNPanel(StackPanel root, Action<string> updateOut)
    {
        root.Children.Add(Header("3: Hệ cơ số (DEC / HEX / OCT / BIN + Bitwise)"));
        var txtA = Box("255", 95);
        var cmbA = new ComboBox { Width = 58, FontSize = 11 };
        foreach (var b in new[] { "DEC", "HEX", "OCT", "BIN" }) cmbA.Items.Add(b);
        cmbA.SelectedIndex = 0;

        var txtB = Box("15", 95);
        var cmbOp = new ComboBox { Width = 66, FontSize = 11 };
        foreach (var op in new[] { "+", "-", "×", "÷", "AND", "OR", "XOR", "XNOR", "NOT" }) cmbOp.Items.Add(op);
        cmbOp.SelectedIndex = 4;

        var outTb = OutputBox();
        int GetBase() => (cmbA.SelectedItem?.ToString()) switch { "HEX" => 16, "OCT" => 8, "BIN" => 2, _ => 10 };

        root.Children.Add(Row(Lbl("A:", 22), txtA, cmbA));
        root.Children.Add(Row(Lbl("Op:", 22), cmbOp, Lbl("B:", 18), txtB));
        root.Children.Add(Row(
            ActionBtn("Đổi A sang 4 hệ", (_, _) =>
            {
                try
                {
                    string rep = CasioClassWizEngine.ConvertBaseAll(txtA.Text, GetBase());
                    outTb.Text = rep;
                    updateOut(rep);
                }
                catch (Exception ex) { outTb.Text = ex.Message; }
            }),
            ActionBtn("Tính A op B", (_, _) =>
            {
                try
                {
                    int bNum = GetBase();
                    string rep = CasioClassWizExtended.ComputeBaseNOperation(txtA.Text, bNum, txtB.Text, bNum, cmbOp.SelectedItem?.ToString() ?? "AND");
                    outTb.Text = rep;
                    updateOut(rep);
                }
                catch (Exception ex) { outTb.Text = ex.Message; }
            })));
        root.Children.Add(outTb);
    }

    internal static void BuildMatrixPanel(StackPanel root, Action<string> updateOut)
    {
        root.Children.Add(Header("4: Ma trận MatA, MatB (2×2 hoặc 3×3)"));
        var sizeCmb = new ComboBox { Width = 78, FontSize = 11, Margin = new Thickness(0, 0, 6, 3) };
        sizeCmb.Items.Add("2 × 2");
        sizeCmb.Items.Add("3 × 3");
        sizeCmb.SelectedIndex = 0;
        root.Children.Add(Row(Lbl("Cỡ ma trận:"), sizeCmb));

        var gridHost = new StackPanel();
        var outTb = OutputBox();
        TextBox[,] boxesA = new TextBox[3, 3];
        TextBox[,] boxesB = new TextBox[3, 3];

        void RebuildGrids()
        {
            gridHost.Children.Clear();
            int n = sizeCmb.SelectedIndex == 1 ? 3 : 2;
            double w = n == 3 ? 42 : 52;
            gridHost.Children.Add(Lbl($"MatA ({n}×{n}):"));
            for (int r = 0; r < n; r++)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                for (int c = 0; c < n; c++)
                {
                    boxesA[r, c] = Box(r == c ? (r + 1).ToString() : (r + c).ToString(), w);
                    sp.Children.Add(boxesA[r, c]);
                }
                gridHost.Children.Add(sp);
            }
            gridHost.Children.Add(Lbl($"MatB ({n}×{n}):"));
            for (int r = 0; r < n; r++)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                for (int c = 0; c < n; c++)
                {
                    boxesB[r, c] = Box(r == c ? "1" : "0", w);
                    sp.Children.Add(boxesB[r, c]);
                }
                gridHost.Children.Add(sp);
            }
        }

        double[,] ReadMat(TextBox[,] src)
        {
            int n = sizeCmb.SelectedIndex == 1 ? 3 : 2;
            var m = new double[n, n];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                    m[r, c] = Num(src[r, c]);
            return m;
        }

        sizeCmb.SelectionChanged += (_, _) => RebuildGrids();
        RebuildGrids();
        root.Children.Add(gridHost);

        root.Children.Add(Row(
            ActionBtn("det(A)", (_, _) => { try { string r = $"det(A) = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.Determinant(ReadMat(boxesA)))}"; outTb.Text = r; updateOut(r); } catch (Exception ex) { outTb.Text = ex.Message; } }),
            ActionBtn("A⁻¹", (_, _) => { try { string r = "A⁻¹ =\n" + CasioClassWizEngine.FormatMatrix(CasioClassWizEngine.InverseMatrix(ReadMat(boxesA))); outTb.Text = r; updateOut(r); } catch (Exception ex) { outTb.Text = ex.Message; } }),
            ActionBtn("Aᵀ", (_, _) => { try { string r = "Aᵀ =\n" + CasioClassWizEngine.FormatMatrix(CasioClassWizEngine.TransposeMatrix(ReadMat(boxesA))); outTb.Text = r; updateOut(r); } catch (Exception ex) { outTb.Text = ex.Message; } }),
            ActionBtn("A+B", (_, _) => { try { string r = "A+B =\n" + CasioClassWizEngine.FormatMatrix(CasioClassWizEngine.AddMatrix(ReadMat(boxesA), ReadMat(boxesB))); outTb.Text = r; updateOut(r); } catch (Exception ex) { outTb.Text = ex.Message; } }),
            ActionBtn("A×B", (_, _) => { try { string r = "A×B =\n" + CasioClassWizEngine.FormatMatrix(CasioClassWizEngine.MultiplyMatrix(ReadMat(boxesA), ReadMat(boxesB))); outTb.Text = r; updateOut(r); } catch (Exception ex) { outTb.Text = ex.Message; } })));
        root.Children.Add(outTb);
    }

    internal static void BuildVectorPanel(StackPanel root, bool isDeg, Action<string> updateOut)
    {
        root.Children.Add(Header("5: Véctơ VctA, VctB (2D hoặc 3D — để z=0 nếu 2D)"));
        var ax = Box("1", 46); var ay = Box("2", 46); var az = Box("3", 46);
        var bx = Box("4", 46); var by = Box("-1", 46); var bz = Box("2", 46);
        var outTb = OutputBox();
        root.Children.Add(Row(Lbl("VctA:"), ax, ay, az));
        root.Children.Add(Row(Lbl("VctB:"), bx, by, bz));
        root.Children.Add(ActionBtn("Tính Dot, Cross, Góc, |a|, |b|", (_, _) =>
        {
            try
            {
                string rep = CasioClassWizEngine.ComputeVectorReport(
                    new[] { Num(ax), Num(ay), Num(az) },
                    new[] { Num(bx), Num(by), Num(bz) },
                    isDeg);
                outTb.Text = rep;
                updateOut(rep);
            }
            catch (Exception ex) { outTb.Text = ex.Message; }
        }));
        root.Children.Add(outTb);
    }

    internal static void BuildStatisticsPanel(StackPanel root, Action<string> updateOut)
    {
        root.Children.Add(Header("6: Thống kê 1 biến & Hồi quy 2 biến"));
        var modeCmb = new ComboBox { Width = 210, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) };
        modeCmb.Items.Add("1: 1-Variable (x̄, σx, sx, Q1, Med, Q3)");
        modeCmb.Items.Add("2: Linear Reg (y = a + bx)");
        modeCmb.Items.Add("3: Quadratic Reg (y = a + bx + cx²)");
        modeCmb.Items.Add("4: Exp Reg (y = a·e^(bx))");
        modeCmb.Items.Add("5: Log Reg (y = a + b·ln x)");
        modeCmb.Items.Add("6: Power Reg (y = a·x^b)");
        modeCmb.SelectedIndex = 0;

        var txtX = Box("2 4 6 8 10", 230);
        var txtY = Box("5 9 13 17 21", 230);
        var yRow = Row(Lbl("Y:"), txtY);
        yRow.Visibility = Visibility.Collapsed;
        modeCmb.SelectionChanged += (_, _) =>
            yRow.Visibility = modeCmb.SelectedIndex == 0 ? Visibility.Collapsed : Visibility.Visible;

        var outTb = OutputBox();
        root.Children.Add(modeCmb);
        root.Children.Add(Row(Lbl("X:"), txtX));
        root.Children.Add(yRow);
        root.Children.Add(ActionBtn("Tính thống kê", (_, _) =>
        {
            try
            {
                var xs = ParseNumberList(txtX.Text);
                string rep;
                if (modeCmb.SelectedIndex == 0)
                {
                    rep = CasioClassWizEngine.ComputeStatistics1Var(xs);
                }
                else
                {
                    var ys = ParseNumberList(txtY.Text);
                    string model = modeCmb.SelectedIndex switch
                    {
                        2 => "Quadratic",
                        3 => "Exp",
                        4 => "Log",
                        5 => "Power",
                        _ => "Linear"
                    };
                    rep = CasioClassWizExtended.ComputeStatistics2VarRegression(xs, ys, model);
                }
                outTb.Text = rep;
                updateOut(rep);
            }
            catch (Exception ex) { outTb.Text = ex.Message; }
        }));
        root.Children.Add(outTb);
    }

    internal static void BuildDistributionPanel(StackPanel root, Action<string> updateOut)
    {
        root.Children.Add(Header("7: Phân phối xác suất (Normal / Binomial / Poisson)"));
        var distCmb = new ComboBox { Width = 230, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) };
        distCmb.Items.Add("1: Normal PD f(x) [x, μ, σ]");
        distCmb.Items.Add("2: Normal CD P(a≤X≤b) [a, b, μ, σ]");
        distCmb.Items.Add("3: Inverse Normal InvNorm [Area, μ, σ]");
        distCmb.Items.Add("4: Binomial PD P(X=k) [k, n, p]");
        distCmb.Items.Add("5: Binomial CD P(X≤k) [k, n, p]");
        distCmb.Items.Add("6: Poisson PD P(X=k) [k, λ]");
        distCmb.Items.Add("7: Poisson CD P(X≤k) [k, λ]");
        distCmb.SelectedIndex = 1;

        var p1 = Box("-1", 48); var p2 = Box("1", 48); var p3 = Box("0", 48); var p4 = Box("1", 48);
        var l1 = Lbl("a:"); var l2 = Lbl("b:"); var l3 = Lbl("μ:"); var l4 = Lbl("σ:");
        var p4Row = Row(l3, p3, l4, p4);

        void SyncLabels()
        {
            p2.Visibility = Visibility.Visible; l2.Visibility = Visibility.Visible;
            p4.Visibility = Visibility.Collapsed; l4.Visibility = Visibility.Collapsed;
            switch (distCmb.SelectedIndex)
            {
                case 0: l1.Text = "x:"; p1.Text = "0"; l2.Text = "μ:"; p2.Text = "0"; l3.Text = "σ:"; p3.Text = "1"; p4Row.Visibility = Visibility.Visible; break;
                case 1: l1.Text = "a:"; p1.Text = "-1"; l2.Text = "b:"; p2.Text = "1"; l3.Text = "μ:"; p3.Text = "0"; l4.Text = "σ:"; p4.Text = "1"; p4Row.Visibility = Visibility.Visible; p4.Visibility = Visibility.Visible; l4.Visibility = Visibility.Visible; break;
                case 2: l1.Text = "Area:"; p1.Text = "0.95"; l2.Text = "μ:"; p2.Text = "0"; l3.Text = "σ:"; p3.Text = "1"; p4Row.Visibility = Visibility.Visible; break;
                case 3:
                case 4: l1.Text = "k:"; p1.Text = "3"; l2.Text = "n:"; p2.Text = "10"; l3.Text = "p:"; p3.Text = "0.5"; p4Row.Visibility = Visibility.Visible; break;
                case 5:
                case 6: l1.Text = "k:"; p1.Text = "2"; l2.Text = "λ:"; p2.Text = "3"; p4Row.Visibility = Visibility.Collapsed; break;
            }
        }
        distCmb.SelectionChanged += (_, _) => SyncLabels();
        SyncLabels();

        var outTb = OutputBox();
        root.Children.Add(distCmb);
        root.Children.Add(Row(l1, p1, l2, p2));
        root.Children.Add(p4Row);
        root.Children.Add(ActionBtn("Tính phân phối", (_, _) =>
        {
            try
            {
                double val = distCmb.SelectedIndex switch
                {
                    0 => CasioClassWizEngine.NormalPdf(Num(p1), Num(p2), Num(p3)),
                    1 => CasioClassWizEngine.NormalCdf(Num(p2), Num(p3), Num(p4)) - CasioClassWizEngine.NormalCdf(Num(p1), Num(p3), Num(p4)),
                    2 => CasioClassWizExtended.InverseNormalCdf(Num(p1), Num(p2), Num(p3)),
                    3 => CasioClassWizEngine.BinomialPm(IntNum(p1), IntNum(p2), Num(p3)),
                    4 => CasioClassWizExtended.BinomialCdf(IntNum(p1), IntNum(p2), Num(p3)),
                    5 => CasioClassWizEngine.PoissonPm(IntNum(p1), Num(p2)),
                    6 => CasioClassWizExtended.PoissonCdf(IntNum(p1), Num(p2)),
                    _ => 0
                };
                string rep = $"Kết quả = {CasioMathEvaluator.FormatResult(val)}";
                outTb.Text = rep;
                updateOut(rep);
            }
            catch (Exception ex) { outTb.Text = ex.Message; }
        }));
        root.Children.Add(outTb);
    }

    internal static void BuildSpreadsheetPanel(StackPanel root, bool isDeg, Action<string> updateOut)
    {
        root.Children.Add(Header("8: Bảng tính Spreadsheet (A1:D4 — hỗ trợ =A1+B1, SUM/MEAN/MIN/MAX)"));
        var grid = new Grid { Margin = new Thickness(0, 2, 0, 3) };
        for (int c = 0; c <= 4; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = c == 0 ? new GridLength(22) : new GridLength(1, GridUnitType.Star) });
        for (int r = 0; r <= 4; r++)
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var cells = new Dictionary<string, TextBox>(StringComparer.OrdinalIgnoreCase);
        for (int c = 1; c <= 4; c++)
        {
            var hdr = Lbl(((char)('A' + c - 1)).ToString());
            hdr.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetRow(hdr, 0); Grid.SetColumn(hdr, c);
            grid.Children.Add(hdr);
        }
        for (int r = 1; r <= 4; r++)
        {
            var rh = Lbl(r.ToString());
            Grid.SetRow(rh, r); Grid.SetColumn(rh, 0);
            grid.Children.Add(rh);
            for (int c = 1; c <= 4; c++)
            {
                string key = $"{(char)('A' + c - 1)}{r}";
                string init = key switch { "A1" => "2", "A2" => "4", "A3" => "6", "B1" => "=A1*2", "C1" => "=SUM(A1:A3)", _ => "" };
                var tb = Box(init, 62, key);
                tb.Margin = new Thickness(1);
                Grid.SetRow(tb, r); Grid.SetColumn(tb, c);
                grid.Children.Add(tb);
                cells[key] = tb;
            }
        }

        var outTb = OutputBox();
        root.Children.Add(grid);
        root.Children.Add(Row(
            ActionBtn("Tính bảng tính (=)", (_, _) =>
            {
                var raw = cells.ToDictionary(kv => kv.Key, kv => kv.Value.Text);
                var vals = CasioClassWizExtended.EvaluateSpreadsheet(raw, isDeg);
                var lines = vals
                    .Where(kv => !string.IsNullOrWhiteSpace(cells[kv.Key].Text))
                    .OrderBy(kv => kv.Key)
                    .Select(kv => $"{kv.Key}: {(double.IsNaN(kv.Value) ? "ERR" : CasioMathEvaluator.FormatResult(kv.Value))}");
                string rep = string.Join("   |   ", lines);
                outTb.Text = string.IsNullOrEmpty(rep) ? "Trống" : rep;
                updateOut(outTb.Text);
            }),
            MiniChip("Xóa ô", (_, _) => { foreach (var tb in cells.Values) tb.Text = ""; outTb.Text = ""; })));
        root.Children.Add(outTb);
    }

    internal static void BuildTablePanel(StackPanel root, bool isDeg, Action<string> updateOut)
    {
        root.Children.Add(Header("9: Bảng giá trị f(x) và g(x)"));
        var fx = Box("x^2 - 2x - 3", 195);
        var gx = Box("x + 1", 195);
        var st = Box("-2", 46); var en = Box("4", 46); var step = Box("1", 46);
        var outTb = OutputBox();

        root.Children.Add(Row(Lbl("f(x)=", 36), fx));
        root.Children.Add(Row(Lbl("g(x)=", 36), gx));
        root.Children.Add(Row(Lbl("Start:"), st, Lbl("End:"), en, Lbl("Step:"), step));
        root.Children.Add(ActionBtn("Tạo bảng f(x), g(x)", (_, _) =>
        {
            try
            {
                string tbl = CasioClassWizEngine.BuildTable(fx.Text, gx.Text, Num(st), Num(en), Num(step), isDeg);
                outTb.Text = tbl;
                updateOut(tbl);
            }
            catch (Exception ex) { outTb.Text = ex.Message; }
        }));
        root.Children.Add(outTb);
    }

    internal static void BuildEquationPanel(StackPanel root, Action<string> updateOut)
    {
        root.Children.Add(Header("A: Phương trình & Hệ phương trình"));
        var typeCmb = new ComboBox { Width = 235, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) };
        typeCmb.Items.Add("1: Hệ 2 ẩn (ax + by = c)");
        typeCmb.Items.Add("2: Hệ 3 ẩn (ax + by + cz = d)");
        typeCmb.Items.Add("3: Hệ 4 ẩn (ax + by + cz + dt = e)");
        typeCmb.Items.Add("4: PT Bậc 2 (ax² + bx + c = 0)");
        typeCmb.Items.Add("5: PT Bậc 3 (ax³ + bx² + cx + d = 0)");
        typeCmb.Items.Add("6: PT Bậc 4 (ax⁴ + bx³ + cx² + dx + e = 0)");
        typeCmb.SelectedIndex = 3;

        var host = new StackPanel();
        var outTb = OutputBox();
        TextBox[] boxes = Array.Empty<TextBox>();

        void Rebuild()
        {
            host.Children.Clear();
            switch (typeCmb.SelectedIndex)
            {
                case 0: // 2x2
                    boxes = new[] { Box("1", 40), Box("1", 40), Box("5", 40), Box("2", 40), Box("-1", 40), Box("1", 40) };
                    host.Children.Add(Row(Lbl("PT1:"), boxes[0], boxes[1], Lbl("="), boxes[2]));
                    host.Children.Add(Row(Lbl("PT2:"), boxes[3], boxes[4], Lbl("="), boxes[5]));
                    break;
                case 1: // 3x3
                    boxes = new[]
                    {
                        Box("1",36), Box("1",36), Box("1",36), Box("6",36),
                        Box("1",36), Box("-1",36), Box("1",36), Box("2",36),
                        Box("2",36), Box("1",36), Box("-1",36), Box("1",36)
                    };
                    for (int r = 0; r < 3; r++)
                        host.Children.Add(Row(Lbl($"{r+1}:"), boxes[r*4], boxes[r*4+1], boxes[r*4+2], Lbl("="), boxes[r*4+3]));
                    break;
                case 2: // 4x4
                    boxes = new[]
                    {
                        Box("1",32), Box("1",32), Box("1",32), Box("1",32), Box("10",34),
                        Box("2",32), Box("-1",32), Box("1",32), Box("0",32), Box("3",34),
                        Box("1",32), Box("2",32), Box("-1",32), Box("1",32), Box("6",34),
                        Box("0",32), Box("1",32), Box("2",32), Box("-1",32), Box("4",34)
                    };
                    for (int r = 0; r < 4; r++)
                        host.Children.Add(Row(Lbl($"{r+1}:"), boxes[r*5], boxes[r*5+1], boxes[r*5+2], boxes[r*5+3], Lbl("="), boxes[r*5+4]));
                    break;
                case 3: // deg 2
                    boxes = new[] { Box("1", 46), Box("-5", 46), Box("6", 46) };
                    host.Children.Add(Row(Lbl("a,b,c:"), boxes[0], boxes[1], boxes[2]));
                    break;
                case 4: // deg 3
                    boxes = new[] { Box("1", 42), Box("-6", 42), Box("11", 42), Box("-6", 42) };
                    host.Children.Add(Row(Lbl("a..d:"), boxes[0], boxes[1], boxes[2], boxes[3]));
                    break;
                case 5: // deg 4
                    boxes = new[] { Box("1", 36), Box("-10", 36), Box("35", 36), Box("-50", 36), Box("24", 36) };
                    host.Children.Add(Row(Lbl("a..e:"), boxes[0], boxes[1], boxes[2], boxes[3], boxes[4]));
                    break;
            }
        }
        typeCmb.SelectionChanged += (_, _) => Rebuild();
        Rebuild();

        root.Children.Add(typeCmb);
        root.Children.Add(host);
        root.Children.Add(ActionBtn("Giải (=)", (_, _) =>
        {
            try
            {
                string rep;
                int mode = typeCmb.SelectedIndex;
                if (mode <= 2)
                {
                    int n = mode + 2;
                    var a = new double[n, n];
                    var b = new double[n];
                    for (int r = 0; r < n; r++)
                    {
                        for (int c = 0; c < n; c++) a[r, c] = Num(boxes[r * (n + 1) + c]);
                        b[r] = Num(boxes[r * (n + 1) + n]);
                    }
                    double[] sol = CasioClassWizEngine.SolveLinearSystem(a, b);
                    string[] names = { "x", "y", "z", "t" };
                    rep = string.Join("\n", sol.Select((v, i) => $"{names[i]} = {CasioMathEvaluator.FormatResult(v)}"));
                }
                else
                {
                    rep = mode switch
                    {
                        3 => CasioClassWizEngine.SolveQuadratic(Num(boxes[0]), Num(boxes[1]), Num(boxes[2])),
                        4 => CasioClassWizEngine.SolveCubic(Num(boxes[0]), Num(boxes[1]), Num(boxes[2]), Num(boxes[3])),
                        5 => CasioClassWizExtended.SolveQuartic(Num(boxes[0]), Num(boxes[1]), Num(boxes[2]), Num(boxes[3]), Num(boxes[4])),
                        _ => ""
                    };
                }
                outTb.Text = rep;
                updateOut(rep);
            }
            catch (Exception ex) { outTb.Text = ex.Message; }
        }));
        root.Children.Add(outTb);
    }

    internal static void BuildInequalityPanel(StackPanel root, Action<string> updateOut)
    {
        root.Children.Add(Header("B: Bất phương trình bậc 2 & bậc 3"));
        var degCmb = new ComboBox { Width = 100, FontSize = 11 };
        degCmb.Items.Add("Bậc 2");
        degCmb.Items.Add("Bậc 3");
        degCmb.SelectedIndex = 0;

        var opCmb = new ComboBox { Width = 54, FontSize = 11 };
        foreach (var o in new[] { ">", ">=", "<", "<=" }) opCmb.Items.Add(o);
        opCmb.SelectedIndex = 2;

        var a = Box("1", 40); var b = Box("-3", 40); var c = Box("2", 40); var d = Box("-6", 40);
        var dHost = Row(Lbl("d:"), d);
        dHost.Visibility = Visibility.Collapsed;
        degCmb.SelectionChanged += (_, _) =>
        {
            dHost.Visibility = degCmb.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            if (degCmb.SelectedIndex == 1) { b.Text = "-6"; c.Text = "11"; }
        };

        var outTb = OutputBox();
        root.Children.Add(Row(degCmb, Lbl("Dấu:"), opCmb));
        root.Children.Add(Row(Lbl("a,b,c:"), a, b, c));
        root.Children.Add(dHost);
        root.Children.Add(ActionBtn("Giải BPT", (_, _) =>
        {
            try
            {
                string op = opCmb.SelectedItem?.ToString() ?? "<";
                string rep = degCmb.SelectedIndex == 0
                    ? CasioClassWizEngine.SolveQuadraticInequality(Num(a), Num(b), Num(c), op)
                    : CasioClassWizExtended.SolveCubicInequality(Num(a), Num(b), Num(c), Num(d), op);
                outTb.Text = rep;
                updateOut(rep);
            }
            catch (Exception ex) { outTb.Text = ex.Message; }
        }));
        root.Children.Add(outTb);
    }

    internal static void BuildRatioPanel(StackPanel root, Action<string> updateOut)
    {
        root.Children.Add(Header("C: Tỉ lệ thức  A : B = X : D  (hoặc A : B = C : X)"));
        var modeCmb = new ComboBox { Width = 140, FontSize = 11 };
        modeCmb.Items.Add("A : B = X : D");
        modeCmb.Items.Add("A : B = C : X");
        modeCmb.SelectedIndex = 0;

        var ta = Box("3", 48); var tb = Box("4", 48); var tc = Box("20", 48);
        var outTb = OutputBox();
        root.Children.Add(Row(modeCmb));
        root.Children.Add(Row(Lbl("A:"), ta, Lbl("B:"), tb, Lbl("D/C:"), tc));
        root.Children.Add(ActionBtn("Tìm X", (_, _) =>
        {
            try
            {
                double a = Num(ta), b = Num(tb), c = Num(tc);
                string rep;
                if (modeCmb.SelectedIndex == 0)
                    rep = CasioClassWizEngine.SolveRatio(a, b, c);
                else
                {
                    if (Math.Abs(a) < 1e-15) throw new DivideByZeroException("A không thể bằng 0.");
                    rep = $"X = {CasioMathEvaluator.FormatResult(b * c / a)}";
                }
                outTb.Text = rep;
                updateOut(rep);
            }
            catch (Exception ex) { outTb.Text = ex.Message; }
        }));
        root.Children.Add(outTb);
    }

    internal static void BuildVerifyPanel(StackPanel root, bool isDeg, double ans, IReadOnlyDictionary<string, double> vars, Action<string> updateOut)
    {
        root.Children.Add(Header("VERIFY: Kiểm tra Đúng / Sai (TRUE / FALSE)"));
        var lhs = Box("sin(30)^2 + cos(30)^2", 110);
        var op = new ComboBox { Width = 48, FontSize = 11 };
        foreach (var s in new[] { "=", "≠", "<", ">", "≤", "≥" }) op.Items.Add(s);
        op.SelectedIndex = 0;
        var rhs = Box("1", 64);
        var outTb = OutputBox();

        root.Children.Add(Row(lhs, op, rhs));
        root.Children.Add(ActionBtn("Kiểm tra (=)", (_, _) =>
        {
            try
            {
                var res = CasioClassWizExtended.EvaluateVerify(lhs.Text, op.SelectedItem?.ToString() ?? "=", rhs.Text, isDeg, ans, vars);
                outTb.Text = res.Report;
                updateOut(res.Report);
            }
            catch (Exception ex) { outTb.Text = ex.Message; }
        }));
        root.Children.Add(outTb);
    }

    internal static void BuildCalculusPanel(StackPanel root, bool isDeg, Action<string> updateOut)
    {
        root.Children.Add(Header("Giải tích: ∫ₐᵇ f(x)dx  |  d/dx  |  Σ  |  SOLVE"));
        var expr = Box("x^2 - 4", 190);
        var aBox = Box("0", 48); var bBox = Box("3", 48);
        var outTb = OutputBox();

        root.Children.Add(Row(Lbl("f(x)=", 36), expr));
        root.Children.Add(Row(Lbl("a / x₀:"), aBox, Lbl("b:"), bBox));
        root.Children.Add(Row(
            ActionBtn("∫ₐᵇ dx", (_, _) => { try { string r = $"∫ = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.DefiniteIntegral(expr.Text, Num(aBox), Num(bBox), isDeg))}"; outTb.Text = r; updateOut(r); } catch (Exception ex) { outTb.Text = ex.Message; } }),
            ActionBtn("d/dx|x₀", (_, _) => { try { string r = $"d/dx = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.Derivative(expr.Text, Num(aBox), isDeg))}"; outTb.Text = r; updateOut(r); } catch (Exception ex) { outTb.Text = ex.Message; } }),
            ActionBtn("Σₐᵇ", (_, _) => { try { string r = $"Σ = {CasioMathEvaluator.FormatResult(CasioClassWizEngine.Summation(expr.Text, IntNum(aBox), IntNum(bBox), isDeg))}"; outTb.Text = r; updateOut(r); } catch (Exception ex) { outTb.Text = ex.Message; } }),
            ActionBtn("SOLVE", (_, _) => { try { string r = $"x ≈ {CasioMathEvaluator.FormatResult(CasioClassWizEngine.SolveRoot(expr.Text, Num(aBox), isDeg))}"; outTb.Text = r; updateOut(r); } catch (Exception ex) { outTb.Text = ex.Message; } })));
        root.Children.Add(outTb);
    }
}
