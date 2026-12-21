using System.Globalization;
using BHT.Core.Models;

namespace BHT.AI.Recognition;

public static class MathExpressionEvaluator
{
    public static bool TryEvaluate(string expression, double xValue, out double result)
    {
        result = double.NaN;
        try
        {
            string expr = NormalizeExpression(expression);
            int pos = 0;
            double val = ParseExpression(expr, ref pos, xValue);
            if (pos < expr.Length || double.IsNaN(val) || double.IsInfinity(val))
                return false;
            result = val;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string NormalizeExpression(string raw)
    {
        string s = raw.Trim();
        int eqIdx = s.IndexOf('=');
        if (eqIdx >= 0 && eqIdx < s.Length - 1)
            s = s[(eqIdx + 1)..];
        s = s.Replace(" ", "").Replace("²", "^2").Replace("³", "^3").Replace("−", "-").Replace("×", "*").Replace("·", "*");
        return s.ToLowerInvariant();
    }

    private static double ParseExpression(string s, ref int pos, double x)
    {
        double left = ParseTerm(s, ref pos, x);
        while (pos < s.Length && (s[pos] == '+' || s[pos] == '-'))
        {
            char op = s[pos++];
            double right = ParseTerm(s, ref pos, x);
            left = op == '+' ? left + right : left - right;
        }
        return left;
    }

    private static double ParseTerm(string s, ref int pos, double x)
    {
        double left = ParsePower(s, ref pos, x);
        while (pos < s.Length)
        {
            if (s[pos] == '*')
            {
                pos++;
                left *= ParsePower(s, ref pos, x);
            }
            else if (s[pos] == '/')
            {
                pos++;
                double denom = ParsePower(s, ref pos, x);
                left = Math.Abs(denom) < 1e-9 ? double.NaN : left / denom;
            }
            else if (s[pos] == 'x' || s[pos] == '(' || char.IsLetter(s[pos]))
            {
                // Implicit multiplication: 2x, 3(x+1), xsin(x)
                left *= ParsePower(s, ref pos, x);
            }
            else
            {
                break;
            }
        }
        return left;
    }

    private static double ParsePower(string s, ref int pos, double x)
    {
        double baseVal = ParseUnary(s, ref pos, x);
        if (pos < s.Length && s[pos] == '^')
        {
            pos++;
            double exp = ParsePower(s, ref pos, x);
            return Math.Pow(baseVal, exp);
        }
        return baseVal;
    }

    private static double ParseUnary(string s, ref int pos, double x)
    {
        if (pos < s.Length && s[pos] == '+')
        {
            pos++;
            return ParseUnary(s, ref pos, x);
        }
        if (pos < s.Length && s[pos] == '-')
        {
            pos++;
            return -ParseUnary(s, ref pos, x);
        }
        return ParsePrimary(s, ref pos, x);
    }

    private static double ParsePrimary(string s, ref int pos, double x)
    {
        if (pos >= s.Length) return double.NaN;

        if (s[pos] == '(')
        {
            pos++;
            double inner = ParseExpression(s, ref pos, x);
            if (pos < s.Length && s[pos] == ')') pos++;
            return inner;
        }

        if (char.IsDigit(s[pos]) || s[pos] == '.')
        {
            int start = pos;
            while (pos < s.Length && (char.IsDigit(s[pos]) || s[pos] == '.')) pos++;
            return double.Parse(s[start..pos], CultureInfo.InvariantCulture);
        }

        if (char.IsLetter(s[pos]))
        {
            int start = pos;
            while (pos < s.Length && char.IsLetter(s[pos])) pos++;
            string ident = s[start..pos];

            if (ident == "x") return x;
            if (ident == "pi") return Math.PI;
            if (ident == "e") return Math.E;

            // Function call with optional parentheses
            double arg = (pos < s.Length && s[pos] == '(')
                ? ParsePrimary(s, ref pos, x)
                : ParsePower(s, ref pos, x);

            return ident switch
            {
                "sin" => Math.Sin(arg),
                "cos" => Math.Cos(arg),
                "tan" => Math.Tan(arg),
                "abs" => Math.Abs(arg),
                "sqrt" => arg >= 0 ? Math.Sqrt(arg) : double.NaN,
                "ln" => arg > 0 ? Math.Log(arg) : double.NaN,
                "log" => arg > 0 ? Math.Log10(arg) : double.NaN,
                "exp" => Math.Exp(arg),
                _ => double.NaN
            };
        }

        return double.NaN;
    }
}

public static class FunctionGraphBuilder
{
    public const double DefaultPxPerUnit = 32.0;

    public static List<BoardElement> BuildGraphElements(
        string functionExpression,
        double worldX,
        double worldY,
        double width = 460,
        double height = 380,
        double xRange = 6.0,
        string curveColorHex = "#FFDC2626",
        double curveThickness = 3.2,
        bool showNumbers = true)
    {
        return BuildMultiGraphElements(
            new[] { (functionExpression, curveColorHex) },
            worldX, worldY, width, height, xRange, curveThickness, showNumbers);
    }

    public static List<BoardElement> BuildMultiGraphElements(
        IReadOnlyList<(string Expression, string ColorHex)> functions,
        double worldX,
        double worldY,
        double width = 460,
        double height = 380,
        double xRange = 6.0,
        double curveThickness = 3.2,
        bool showNumbers = true)
    {
        var elements = new List<BoardElement>();
        double w = Math.Max(220, width);
        double h = Math.Max(180, height);
        double ox = worldX + w * 0.5;
        double oy = worldY + h * 0.5;

        elements.Add(new ShapeElement
        {
            ShapeKind = ShapeKind.CoordinateAxis,
            X = worldX,
            Y = worldY,
            Width = w,
            Height = h,
            StrokeColorHex = "#FF1E293B",
            StrokeThickness = 2.2,
            ShowGridNumbers = showNumbers
        });

        double maxUnitsX = Math.Min(xRange, (w * 0.5 - 16) / DefaultPxPerUnit);
        double maxUnitsY = (h * 0.5 - 16) / DefaultPxPerUnit;

        for (int idx = 0; idx < functions.Count; idx++)
        {
            var (expr, col) = functions[idx];
            if (string.IsNullOrWhiteSpace(expr)) continue;

            SampleAndPlotCurve(elements, expr, ox, oy, h, maxUnitsX, maxUnitsY, col, curveThickness);

            string displayEq = expr.Contains('=') ? expr.Trim() : $"y = {expr.Trim()}";
            elements.Add(new TextElement
            {
                X = worldX + 12,
                Y = worldY + 8 + idx * 36,
                Width = Math.Max(180, displayEq.Length * 13 + 24),
                Height = 32,
                Text = displayEq,
                FontFamily = "Cambria Math",
                FontSize = 18,
                ColorHex = col,
                BackgroundHex = "#EEFFFFFF",
                IsBold = true
            });
        }

        return elements;
    }

    public static List<BoardElement> BuildPointMarker(
        double axisX,
        double axisY,
        double axisW,
        double axisH,
        double mathX,
        double mathY,
        string label = "M",
        string colorHex = "#FF7C3AED")
    {
        var list = new List<BoardElement>();
        double ox = axisX + axisW * 0.5;
        double oy = axisY + axisH * 0.5;
        double px = ox + mathX * DefaultPxPerUnit;
        double py = oy - mathY * DefaultPxPerUnit;

        // Dashed projections onto Ox and Oy
        if (Math.Abs(mathY) > 1e-3)
        {
            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.DashedLine,
                IsDashed = true,
                X = Math.Min(px, px),
                Y = Math.Min(py, oy),
                Width = 2,
                Height = Math.Max(2, Math.Abs(oy - py)),
                ControlPoints = { new InkPoint(px, py), new InkPoint(px, oy) },
                StrokeColorHex = colorHex,
                StrokeThickness = 1.8
            });
        }
        if (Math.Abs(mathX) > 1e-3)
        {
            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.DashedLine,
                IsDashed = true,
                X = Math.Min(px, ox),
                Y = Math.Min(py, py),
                Width = Math.Max(2, Math.Abs(ox - px)),
                Height = 2,
                ControlPoints = { new InkPoint(px, py), new InkPoint(ox, py) },
                StrokeColorHex = colorHex,
                StrokeThickness = 1.8
            });
        }

        const double dotR = 5.5;
        list.Add(new ShapeElement
        {
            ShapeKind = ShapeKind.Circle,
            X = px - dotR,
            Y = py - dotR,
            Width = dotR * 2,
            Height = dotR * 2,
            StrokeColorHex = colorHex,
            FillColorHex = colorHex,
            StrokeThickness = 2
        });

        string ptLabel = string.IsNullOrWhiteSpace(label)
            ? $"({mathX:0.##}; {mathY:0.##})"
            : $"{label.Trim()}({mathX:0.##}; {mathY:0.##})";
        list.Add(new TextElement
        {
            X = px + 8,
            Y = py - 24,
            Width = Math.Max(90, ptLabel.Length * 10 + 16),
            Height = 28,
            Text = ptLabel,
            FontSize = 14,
            ColorHex = colorHex,
            BackgroundHex = "#DDFFFFFF",
            IsBold = true
        });
        return list;
    }

    public static List<BoardElement> BuildValueTableElements(
        string functionExpression,
        double startX,
        double stepX,
        int count,
        double worldX,
        double worldY,
        string colorHex = "#FF1E40AF")
    {
        var list = new List<BoardElement>();
        int cols = Math.Clamp(count, 3, 9);
        double cellW = 54, rowH = 32, headerW = 52;
        double totalW = headerW + cols * cellW;

        list.Add(new ShapeElement { ShapeKind = ShapeKind.Rectangle, X = worldX, Y = worldY, Width = totalW, Height = rowH * 2, StrokeColorHex = colorHex, FillColorHex = "#FFFFFFFF", StrokeThickness = 2.0 });
        list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = worldX, Y = worldY + rowH, Width = totalW, Height = 2, ControlPoints = { new(worldX, worldY + rowH), new(worldX + totalW, worldY + rowH) }, StrokeColorHex = colorHex, StrokeThickness = 1.6 });

        list.Add(new TextElement { X = worldX, Y = worldY, Width = headerW, Height = rowH, Text = "x", FontSize = 15, IsBold = true, ColorHex = colorHex, Alignment = "Center" });
        list.Add(new TextElement { X = worldX, Y = worldY + rowH, Width = headerW, Height = rowH, Text = "y", FontSize = 15, IsBold = true, ColorHex = "#FFDC2626", Alignment = "Center" });

        for (int i = 0; i < cols; i++)
        {
            double vx = startX + i * stepX;
            double cx = worldX + headerW + i * cellW;
            list.Add(new ShapeElement { ShapeKind = ShapeKind.Line, X = cx, Y = worldY, Width = 2, Height = rowH * 2, ControlPoints = { new(cx, worldY), new(cx, worldY + rowH * 2) }, StrokeColorHex = colorHex, StrokeThickness = 1.2 });
            list.Add(new TextElement { X = cx, Y = worldY, Width = cellW, Height = rowH, Text = $"{vx:0.##}", FontSize = 14, IsBold = true, ColorHex = "#FF1E293B", Alignment = "Center" });
            string yText = MathExpressionEvaluator.TryEvaluate(functionExpression, vx, out double vy) ? $"{vy:0.##}" : "∅";
            list.Add(new TextElement { X = cx, Y = worldY + rowH, Width = cellW, Height = rowH, Text = yText, FontSize = 14, IsBold = true, ColorHex = "#FFDC2626", Alignment = "Center" });
        }
        return list;
    }

    public static List<BoardElement> BuildCoordinateGridElements(
        double axisX, double axisY, double width = 460, double height = 380,
        bool showNumbers = true, bool showGridLines = true)
    {
        var list = new List<BoardElement>();
        double w = Math.Max(220, width);
        double h = Math.Max(180, height);
        double ox = axisX + w * 0.5;
        double oy = axisY + h * 0.5;

        if (showGridLines)
        {
            int nx = (int)Math.Floor((w * 0.5 - 10) / DefaultPxPerUnit);
            for (int i = -nx; i <= nx; i++)
            {
                if (i == 0) continue;
                double gx = ox + i * DefaultPxPerUnit;
                list.Add(new ShapeElement
                {
                    ShapeKind = ShapeKind.Line,
                    X = gx, Y = axisY + 8, Width = 1, Height = h - 16,
                    ControlPoints = { new(gx, axisY + 8), new(gx, axisY + h - 8) },
                    StrokeColorHex = "#3364748B", StrokeThickness = 0.9
                });
            }
            int ny = (int)Math.Floor((h * 0.5 - 10) / DefaultPxPerUnit);
            for (int j = -ny; j <= ny; j++)
            {
                if (j == 0) continue;
                double gy = oy - j * DefaultPxPerUnit;
                list.Add(new ShapeElement
                {
                    ShapeKind = ShapeKind.Line,
                    X = axisX + 8, Y = gy, Width = w - 16, Height = 1,
                    ControlPoints = { new(axisX + 8, gy), new(axisX + w - 8, gy) },
                    StrokeColorHex = "#3364748B", StrokeThickness = 0.9
                });
            }
        }

        list.Add(new ShapeElement
        {
            ShapeKind = ShapeKind.CoordinateAxis,
            X = axisX, Y = axisY, Width = w, Height = h,
            StrokeColorHex = "#FF1E293B", StrokeThickness = 2.2,
            ShowGridNumbers = showNumbers
        });
        return list;
    }

    public static List<BoardElement> BuildTangentLineElements(
        string expr, double x0, double axisX, double axisY, double axisW, double axisH,
        double xRange = 6.0, string colorHex = "#FF059669")
    {
        var list = new List<BoardElement>();
        if (!MathExpressionEvaluator.TryEvaluate(expr, x0, out double y0)) return list;
        const double h = 1e-4;
        if (!MathExpressionEvaluator.TryEvaluate(expr, x0 + h, out double yp) ||
            !MathExpressionEvaluator.TryEvaluate(expr, x0 - h, out double ym)) return list;

        double slope = (yp - ym) / (2 * h);
        double intercept = y0 - slope * x0;

        double ox = axisX + axisW * 0.5;
        double oy = axisY + axisH * 0.5;
        double maxX = Math.Min(xRange, (axisW * 0.5 - 12) / DefaultPxPerUnit);
        double maxY = (axisH * 0.5 - 12) / DefaultPxPerUnit;

        double lx1 = x0 - 3.0, lx2 = x0 + 3.0;
        lx1 = Math.Max(-maxX, lx1);
        lx2 = Math.Min(maxX, lx2);
        double ly1 = Math.Clamp(slope * lx1 + intercept, -maxY, maxY);
        double ly2 = Math.Clamp(slope * lx2 + intercept, -maxY, maxY);

        // Recompute clipped x if y was clamped
        if (Math.Abs(slope) > 1e-6)
        {
            lx1 = Math.Clamp((ly1 - intercept) / slope, -maxX, maxX);
            lx2 = Math.Clamp((ly2 - intercept) / slope, -maxX, maxX);
        }

        double sx1 = ox + lx1 * DefaultPxPerUnit, sy1 = oy - ly1 * DefaultPxPerUnit;
        double sx2 = ox + lx2 * DefaultPxPerUnit, sy2 = oy - ly2 * DefaultPxPerUnit;
        list.Add(new ShapeElement
        {
            ShapeKind = ShapeKind.Line,
            X = Math.Min(sx1, sx2), Y = Math.Min(sy1, sy2),
            Width = Math.Max(2, Math.Abs(sx2 - sx1)), Height = Math.Max(2, Math.Abs(sy2 - sy1)),
            ControlPoints = { new(sx1, sy1), new(sx2, sy2) },
            StrokeColorHex = colorHex, StrokeThickness = 2.4
        });

        list.AddRange(BuildPointMarker(axisX, axisY, axisW, axisH, x0, y0, "T", colorHex));

        string eq = intercept >= 0
            ? $"y = {slope:0.##}x + {intercept:0.##}"
            : $"y = {slope:0.##}x - {Math.Abs(intercept):0.##}";
        list.Add(new TextElement
        {
            X = ox + x0 * DefaultPxPerUnit + 12,
            Y = oy - y0 * DefaultPxPerUnit + 6,
            Width = Math.Max(140, eq.Length * 9.5 + 16),
            Height = 26,
            Text = eq,
            FontFamily = "Cambria Math",
            FontSize = 14,
            ColorHex = colorHex,
            BackgroundHex = "#EEFFFFFF",
            IsBold = true
        });
        return list;
    }

    public static List<BoardElement> BuildAsymptoteElements(
        bool isVertical, double value, double axisX, double axisY, double axisW, double axisH,
        string colorHex = "#FFEA580C")
    {
        var list = new List<BoardElement>();
        double ox = axisX + axisW * 0.5;
        double oy = axisY + axisH * 0.5;

        if (isVertical)
        {
            double px = ox + value * DefaultPxPerUnit;
            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.DashedLine, IsDashed = true,
                X = px, Y = axisY + 8, Width = 2, Height = Math.Max(10, axisH - 16),
                ControlPoints = { new(px, axisY + 8), new(px, axisY + axisH - 8) },
                StrokeColorHex = colorHex, StrokeThickness = 2.0
            });
            list.Add(new TextElement
            {
                X = px + 6, Y = axisY + 12, Width = 78, Height = 24,
                Text = $"x = {value:0.##}", FontSize = 13, IsBold = true,
                ColorHex = colorHex, BackgroundHex = "#EEFFFFFF"
            });
        }
        else
        {
            double py = oy - value * DefaultPxPerUnit;
            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.DashedLine, IsDashed = true,
                X = axisX + 8, Y = py, Width = Math.Max(10, axisW - 16), Height = 2,
                ControlPoints = { new(axisX + 8, py), new(axisX + axisW - 8, py) },
                StrokeColorHex = colorHex, StrokeThickness = 2.0
            });
            list.Add(new TextElement
            {
                X = axisX + 12, Y = py - 24, Width = 78, Height = 24,
                Text = $"y = {value:0.##}", FontSize = 13, IsBold = true,
                ColorHex = colorHex, BackgroundHex = "#EEFFFFFF"
            });
        }
        return list;
    }

    public static List<BoardElement> BuildIntersectionPointsElements(
        string expr1, string expr2, double axisX, double axisY, double axisW, double axisH,
        double xRange = 6.0, string colorHex = "#FF7C3AED")
    {
        var list = new List<BoardElement>();
        double maxX = Math.Min(xRange, (axisW * 0.5 - 14) / DefaultPxPerUnit);
        int steps = 240;
        double dx = (2 * maxX) / steps;
        double prevX = -maxX;
        double? prevDiff = Diff(expr1, expr2, prevX);
        int found = 0;

        for (int i = 1; i <= steps && found < 6; i++)
        {
            double curX = -maxX + i * dx;
            double? curDiff = Diff(expr1, expr2, curX);
            if (prevDiff.HasValue && curDiff.HasValue && Math.Abs(prevDiff.Value) < 50 && Math.Abs(curDiff.Value) < 50)
            {
                if (prevDiff.Value * curDiff.Value <= 0)
                {
                    // Bisection refinement
                    double lo = prevX, hi = curX, fLo = prevDiff.Value;
                    for (int k = 0; k < 20; k++)
                    {
                        double mid = (lo + hi) * 0.5;
                        double? fm = Diff(expr1, expr2, mid);
                        if (!fm.HasValue) break;
                        if (fLo * fm.Value <= 0) hi = mid;
                        else { lo = mid; fLo = fm.Value; }
                    }
                    double rx = (lo + hi) * 0.5;
                    if (MathExpressionEvaluator.TryEvaluate(expr1, rx, out double ry))
                    {
                        found++;
                        list.AddRange(BuildPointMarker(axisX, axisY, axisW, axisH, rx, ry, $"I{found}", colorHex));
                    }
                }
            }
            prevX = curX;
            prevDiff = curDiff;
        }
        return list;
    }

    public static List<BoardElement> BuildExtremaPointsElements(
        string expr, double axisX, double axisY, double axisW, double axisH,
        double xRange = 6.0, string colorHex = "#FFDC2626")
    {
        var list = new List<BoardElement>();
        double maxX = Math.Min(xRange, (axisW * 0.5 - 14) / DefaultPxPerUnit);
        int steps = 200;
        double dx = (2 * maxX) / steps;
        const double h = 1e-4;
        double? prevD = Deriv(expr, -maxX, h);
        double prevX = -maxX;
        int found = 0;

        for (int i = 1; i <= steps && found < 6; i++)
        {
            double curX = -maxX + i * dx;
            double? curD = Deriv(expr, curX, h);
            if (prevD.HasValue && curD.HasValue && Math.Abs(prevD.Value) < 40 && Math.Abs(curD.Value) < 40)
            {
                if (prevD.Value * curD.Value < 0)
                {
                    double ex = (prevX + curX) * 0.5;
                    if (MathExpressionEvaluator.TryEvaluate(expr, ex, out double ey))
                    {
                        string lbl = prevD.Value > 0 ? "CĐ" : "CT";
                        found++;
                        list.AddRange(BuildPointMarker(axisX, axisY, axisW, axisH, ex, ey, lbl, colorHex));
                    }
                }
            }
            prevX = curX;
            prevD = curD;
        }
        return list;
    }

    public static List<BoardElement> BuildShadedAreaElements(
        string expr, double a, double b, double axisX, double axisY, double axisW, double axisH,
        string colorHex = "#553B82F6")
    {
        var list = new List<BoardElement>();
        if (a > b) (a, b) = (b, a);
        double ox = axisX + axisW * 0.5;
        double oy = axisY + axisH * 0.5;
        double maxY = (axisH * 0.5 - 12) / DefaultPxPerUnit;
        int bars = 26;
        double dx = (b - a) / bars;
        double area = 0;

        for (int i = 0; i <= bars; i++)
        {
            double ux = a + i * dx;
            if (!MathExpressionEvaluator.TryEvaluate(expr, ux, out double uy)) continue;
            if (i < bars && MathExpressionEvaluator.TryEvaluate(expr, ux + dx * 0.5, out double um))
                area += um * dx;

            double clampedY = Math.Clamp(uy, -maxY, maxY);
            double px = ox + ux * DefaultPxPerUnit;
            double py = oy - clampedY * DefaultPxPerUnit;
            if (Math.Abs(py - oy) < 2) continue;

            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.Line,
                X = px, Y = Math.Min(py, oy),
                Width = 2, Height = Math.Max(2, Math.Abs(oy - py)),
                ControlPoints = { new(px, oy), new(px, py) },
                StrokeColorHex = colorHex, StrokeThickness = Math.Max(2, (b - a) * DefaultPxPerUnit / bars * 0.65)
            });
        }

        double midX = (a + b) * 0.5;
        list.Add(new TextElement
        {
            X = ox + midX * DefaultPxPerUnit - 36,
            Y = oy + 8,
            Width = 96, Height = 26,
            Text = $"S ≈ {area:0.##}",
            FontSize = 13.5, IsBold = true,
            ColorHex = "#FF1D4ED8", BackgroundHex = "#EEFFFFFF", Alignment = "Center"
        });
        return list;
    }

    private static double? Diff(string e1, string e2, double x)
    {
        if (MathExpressionEvaluator.TryEvaluate(e1, x, out double y1) &&
            MathExpressionEvaluator.TryEvaluate(e2, x, out double y2))
            return y1 - y2;
        return null;
    }

    private static double? Deriv(string expr, double x, double h)
    {
        if (MathExpressionEvaluator.TryEvaluate(expr, x + h, out double yp) &&
            MathExpressionEvaluator.TryEvaluate(expr, x - h, out double ym))
            return (yp - ym) / (2 * h);
        return null;
    }

    private static void SampleAndPlotCurve(
        List<BoardElement> elements,
        string functionExpression,
        double ox, double oy, double h,
        double maxUnitsX, double maxUnitsY,
        string curveColorHex, double curveThickness)
    {
        var currentSegment = new List<InkPoint>();
        int samples = 200;
        for (int i = 0; i <= samples; i++)
        {
            double ux = -maxUnitsX + (2.0 * maxUnitsX * i / samples);
            if (MathExpressionEvaluator.TryEvaluate(functionExpression, ux, out double uy) &&
                Math.Abs(uy) <= maxUnitsY + 0.6)
            {
                double px = ox + ux * DefaultPxPerUnit;
                double py = oy - uy * DefaultPxPerUnit;

                if (currentSegment.Count > 0 && Math.Abs(py - currentSegment[^1].Y) > h * 0.45)
                {
                    FlushCurveSegment(elements, currentSegment, curveColorHex, curveThickness);
                    currentSegment = new List<InkPoint>();
                }
                currentSegment.Add(new InkPoint(px, py));
            }
            else if (currentSegment.Count > 0)
            {
                FlushCurveSegment(elements, currentSegment, curveColorHex, curveThickness);
                currentSegment = new List<InkPoint>();
            }
        }
        FlushCurveSegment(elements, currentSegment, curveColorHex, curveThickness);
    }

    private static void FlushCurveSegment(List<BoardElement> output, List<InkPoint> pts, string colorHex, double thickness)
    {
        if (pts.Count < 2) return;
        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X);
        double minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
        output.Add(new ShapeElement
        {
            ShapeKind = ShapeKind.Curve,
            X = minX,
            Y = minY,
            Width = Math.Max(4, maxX - minX),
            Height = Math.Max(4, maxY - minY),
            ControlPoints = pts.ToList(),
            StrokeColorHex = colorHex,
            StrokeThickness = thickness
        });
    }
}
