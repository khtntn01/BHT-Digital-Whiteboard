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
                "sinh" => Math.Sinh(arg),
                "cosh" => Math.Cosh(arg),
                "tanh" => Math.Tanh(arg),
                "abs" => Math.Abs(arg),
                "sqrt" => arg >= 0 ? Math.Sqrt(arg) : double.NaN,
                "cbrt" => Math.Cbrt(arg),
                "ln" => arg > 0 ? Math.Log(arg) : double.NaN,
                "log" => arg > 0 ? Math.Log10(arg) : double.NaN,
                "exp" => Math.Exp(arg),
                _ => double.NaN
            };
        }

        return double.NaN;
    }
}

public readonly record struct GraphAxisMapping(
    double AxisX, double AxisY, double AxisW, double AxisH,
    double XMin, double XMax, double YMin, double YMax,
    double TickStepX, double TickStepY,
    bool UseExplicitBounds, double LegacyPxPerUnit)
{
    public const double PlotPad = 22.0;

    public static GraphAxisMapping FromLegacyCenter(
        double axisX, double axisY, double axisW, double axisH, double pxPerUnit = 32.0)
    {
        double w = Math.Max(220, axisW);
        double h = Math.Max(180, axisH);
        double step = Math.Clamp(pxPerUnit <= 0 ? 32.0 : pxPerUnit, 14.0, 96.0);
        double halfX = Math.Max(1.0, (w * 0.5 - 16.0) / step);
        double halfY = Math.Max(1.0, (h * 0.5 - 16.0) / step);
        return new GraphAxisMapping(axisX, axisY, w, h, -halfX, halfX, -halfY, halfY, 1.0, 1.0, false, step);
    }

    public static GraphAxisMapping FromExplicit(
        double axisX, double axisY, double axisW, double axisH,
        double xMin, double xMax, double yMin, double yMax,
        double tickStepX = 1.0, double tickStepY = 1.0)
    {
        double w = Math.Max(220, axisW);
        double h = Math.Max(180, axisH);
        if (xMax <= xMin) xMax = xMin + 12.0;
        if (yMax <= yMin) yMax = yMin + 10.0;
        return new GraphAxisMapping(
            axisX, axisY, w, h,
            xMin, xMax, yMin, yMax,
            tickStepX > 1e-6 ? tickStepX : 1.0,
            tickStepY > 1e-6 ? tickStepY : 1.0,
            true, 32.0);
    }

    public static GraphAxisMapping FromAxis(ShapeElement axis)
    {
        bool explicitBounds = axis.AxisUseExplicitBounds
                              || Math.Abs(axis.AxisTickStepX - 1.0) > 1e-6
                              || Math.Abs(axis.AxisTickStepY - 1.0) > 1e-6;
        if (!explicitBounds)
            return FromLegacyCenter(axis.X, axis.Y, axis.Width, axis.Height, axis.AxisPixelsPerUnit);

        return FromExplicit(
            axis.X, axis.Y, axis.Width, axis.Height,
            axis.GraphXMin, axis.GraphXMax > axis.GraphXMin ? axis.GraphXMax : axis.GraphXMin + 12.0,
            axis.AxisYMin, axis.AxisYMax > axis.AxisYMin ? axis.AxisYMax : axis.AxisYMin + 10.0,
            axis.AxisTickStepX, axis.AxisTickStepY);
    }

    public double PxPerUnitX => UseExplicitBounds
        ? Math.Max(40.0, AxisW - 2.0 * PlotPad) / Math.Max(1e-6, XMax - XMin)
        : LegacyPxPerUnit;

    public double PxPerUnitY => UseExplicitBounds
        ? Math.Max(40.0, AxisH - 2.0 * PlotPad) / Math.Max(1e-6, YMax - YMin)
        : LegacyPxPerUnit;

    public double ToWorldX(double ux) => UseExplicitBounds
        ? (AxisX + PlotPad) + (ux - XMin) * PxPerUnitX
        : AxisX + AxisW * 0.5 + ux * LegacyPxPerUnit;

    public double ToWorldY(double uy) => UseExplicitBounds
        ? (AxisY + AxisH - PlotPad) - (uy - YMin) * PxPerUnitY
        : AxisY + AxisH * 0.5 - uy * LegacyPxPerUnit;

    public double OriginAxisWorldX => UseExplicitBounds
        ? Math.Clamp(ToWorldX(0), AxisX + PlotPad, AxisX + AxisW - PlotPad)
        : AxisX + AxisW * 0.5;

    public double OriginAxisWorldY => UseExplicitBounds
        ? Math.Clamp(ToWorldY(0), AxisY + PlotPad, AxisY + AxisH - PlotPad)
        : AxisY + AxisH * 0.5;

    public (double MathX, double MathY) ToMath(double worldX, double worldY)
    {
        if (!UseExplicitBounds)
        {
            double mx = (worldX - (AxisX + AxisW * 0.5)) / LegacyPxPerUnit;
            double my = ((AxisY + AxisH * 0.5) - worldY) / LegacyPxPerUnit;
            return (mx, my);
        }
        double u = XMin + (worldX - (AxisX + PlotPad)) / PxPerUnitX;
        double v = YMin + ((AxisY + AxisH - PlotPad) - worldY) / PxPerUnitY;
        return (u, v);
    }

    public bool ContainsWorld(double worldX, double worldY, double margin = 12.0) =>
        worldX >= AxisX - margin && worldX <= AxisX + AxisW + margin &&
        worldY >= AxisY - margin && worldY <= AxisY + AxisH + margin;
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
        bool showNumbers = true,
        bool showGridLines = false,
        bool showAxisNames = true,
        double pxPerUnit = DefaultPxPerUnit,
        bool isDashed = false,
        double? xMinCustom = null,
        double? xMaxCustom = null,
        string axisStrokeColorHex = "#FF1E293B",
        double axisStrokeThickness = 2.2,
        double axisOpacity = 1.0,
        string axisDashPattern = "Solid",
        double? yMinCustom = null,
        double? yMaxCustom = null,
        double tickStepX = 1.0,
        double tickStepY = 1.0,
        IReadOnlyList<GraphPointSpec>? points = null,
        string connectPointsMode = "None",
        string connectColorHex = "#FF7C3AED",
        bool showOriginLabel = true)
    {
        var elements = new List<BoardElement>();
        double w = Math.Max(220, width);
        double h = Math.Max(180, height);
        double step = Math.Clamp(pxPerUnit <= 0 ? DefaultPxPerUnit : pxPerUnit, 14.0, 96.0);

        bool explicitBounds = xMinCustom.HasValue || xMaxCustom.HasValue ||
                              yMinCustom.HasValue || yMaxCustom.HasValue ||
                              Math.Abs(tickStepX - 1.0) > 1e-6 || Math.Abs(tickStepY - 1.0) > 1e-6 ||
                              (points != null && points.Count > 0);

        double effXMin = xMinCustom ?? -xRange;
        double effXMax = xMaxCustom ?? xRange;
        if (effXMin >= effXMax) { effXMin = -xRange; effXMax = xRange; }

        double defaultHalfY = Math.Round((h * 0.5 - 16.0) / step, 1);
        double effYMin = yMinCustom ?? -Math.Max(2.0, defaultHalfY);
        double effYMax = yMaxCustom ?? Math.Max(2.0, defaultHalfY);
        if (effYMin >= effYMax) { effYMin = -5.0; effYMax = 5.0; }

        var map = explicitBounds
            ? GraphAxisMapping.FromExplicit(worldX, worldY, w, h, effXMin, effXMax, effYMin, effYMax, tickStepX, tickStepY)
            : GraphAxisMapping.FromLegacyCenter(worldX, worldY, w, h, step);

        var validFuncs = functions
            .Where(f => !string.IsNullOrWhiteSpace(f.Expression))
            .Select(f => new GraphFunctionSpec { Expression = f.Expression.Trim(), ColorHex = f.ColorHex })
            .ToList();

        var clonedPoints = points?.Select(p => p.Clone()).ToList() ?? new List<GraphPointSpec>();

        elements.Add(new ShapeElement
        {
            ShapeKind = ShapeKind.CoordinateAxis,
            X = worldX,
            Y = worldY,
            Width = w,
            Height = h,
            StrokeColorHex = axisStrokeColorHex,
            StrokeThickness = Math.Clamp(axisStrokeThickness, 0.5, 16),
            Opacity = Math.Clamp(axisOpacity, 0.1, 1.0),
            LineDashPattern = string.IsNullOrWhiteSpace(axisDashPattern) ? "Solid" : axisDashPattern,
            IsDashed = !string.Equals(axisDashPattern, "Solid", StringComparison.OrdinalIgnoreCase),
            ShowGridNumbers = showNumbers,
            ShowGridLines = showGridLines,
            ShowAxisNames = showAxisNames,
            ShowOriginLabel = showOriginLabel,
            AxisPixelsPerUnit = step,
            AxisUseExplicitBounds = explicitBounds,
            GraphFunctions = validFuncs,
            GraphPoints = clonedPoints,
            GraphConnectPointsMode = string.IsNullOrWhiteSpace(connectPointsMode) ? "None" : connectPointsMode,
            GraphConnectColorHex = string.IsNullOrWhiteSpace(connectColorHex) ? "#FF7C3AED" : connectColorHex,
            GraphXMin = effXMin,
            GraphXMax = effXMax,
            AxisYMin = effYMin,
            AxisYMax = effYMax,
            AxisTickStepX = tickStepX > 1e-6 ? tickStepX : 1.0,
            AxisTickStepY = tickStepY > 1e-6 ? tickStepY : 1.0,
            GraphCurveThickness = curveThickness,
            GraphCurveDashed = isDashed
        });

        double plotXMin = explicitBounds ? effXMin : Math.Max(-(w * 0.5 - 16) / step, effXMin);
        double plotXMax = explicitBounds ? effXMax : Math.Min((w * 0.5 - 16) / step, effXMax);
        double plotYMin = explicitBounds ? effYMin : -(h * 0.5 - 16) / step;
        double plotYMax = explicitBounds ? effYMax : (h * 0.5 - 16) / step;

        for (int idx = 0; idx < validFuncs.Count; idx++)
        {
            var spec = validFuncs[idx];
            SampleAndPlotCurveMapped(elements, spec.Expression, map, plotXMin, plotXMax, plotYMin, plotYMax, spec.ColorHex, curveThickness, isDashed);

            string displayEq = spec.Expression.Contains('=') ? spec.Expression : $"y = {spec.Expression}";
            elements.Add(new TextElement
            {
                X = worldX + 12,
                Y = worldY + 8 + idx * 32,
                Width = Math.Max(180, displayEq.Length * 12 + 22),
                Height = 28,
                Text = displayEq,
                FontFamily = "Cambria Math",
                FontSize = 17,
                ColorHex = spec.ColorHex,
                BackgroundHex = "#EEFFFFFF",
                IsBold = true
            });
        }

        if (!string.Equals(connectPointsMode, "None", StringComparison.OrdinalIgnoreCase) && clonedPoints.Count >= 2)
        {
            elements.AddRange(BuildConnectedPointsElements(map, clonedPoints, connectPointsMode, connectColorHex, curveThickness, isDashed));
        }

        foreach (var pt in clonedPoints)
        {
            if (pt.IsVisible)
                elements.AddRange(BuildPointMarker(map, pt.X, pt.Y, pt.Label, pt.ColorHex, pt.ShowProjections));
        }

        return elements;
    }

    public static List<BoardElement> BuildConnectedPointsElements(
        GraphAxisMapping map,
        IReadOnlyList<GraphPointSpec> points,
        string connectMode,
        string colorHex = "#FF7C3AED",
        double thickness = 2.8,
        bool isDashed = false)
    {
        var output = new List<BoardElement>();
        if (points.Count < 2 || string.Equals(connectMode, "None", StringComparison.OrdinalIgnoreCase))
            return output;

        var worldPts = points.Select(p => new InkPoint(map.ToWorldX(p.X), map.ToWorldY(p.Y))).ToList();
        if (string.Equals(connectMode, "Smooth", StringComparison.OrdinalIgnoreCase) && worldPts.Count >= 3)
        {
            var smooth = InterpolateCatmullRom(worldPts, 16);
            FlushCurveSegment(output, smooth, colorHex, thickness, isDashed);
            return output;
        }

        if (string.Equals(connectMode, "ClosedPolygon", StringComparison.OrdinalIgnoreCase))
            worldPts.Add(worldPts[0]);

        FlushCurveSegment(output, worldPts, colorHex, thickness, isDashed);
        return output;
    }

    private static List<InkPoint> InterpolateCatmullRom(IReadOnlyList<InkPoint> pts, int samplesPerSeg)
    {
        var result = new List<InkPoint>();
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var p0 = pts[Math.Max(0, i - 1)];
            var p1 = pts[i];
            var p2 = pts[i + 1];
            var p3 = pts[Math.Min(pts.Count - 1, i + 2)];

            for (int s = 0; s < samplesPerSeg; s++)
            {
                double t = (double)s / samplesPerSeg;
                double t2 = t * t;
                double t3 = t2 * t;
                double x = 0.5 * ((2 * p1.X) +
                                  (-p0.X + p2.X) * t +
                                  (2 * p0.X - 5 * p1.X + 4 * p2.X - p3.X) * t2 +
                                  (-p0.X + 3 * p1.X - 3 * p2.X + p3.X) * t3);
                double y = 0.5 * ((2 * p1.Y) +
                                  (-p0.Y + p2.Y) * t +
                                  (2 * p0.Y - 5 * p1.Y + 4 * p2.Y - p3.Y) * t2 +
                                  (-p0.Y + 3 * p1.Y - 3 * p2.Y + p3.Y) * t3);
                result.Add(new InkPoint(x, y));
            }
        }
        result.Add(pts[^1]);
        return result;
    }

    public static List<BoardElement> BuildPointMarker(
        GraphAxisMapping map,
        double mathX,
        double mathY,
        string label = "M",
        string colorHex = "#FF7C3AED",
        bool showProjections = true)
    {
        var list = new List<BoardElement>();
        double ox = map.OriginAxisWorldX;
        double oy = map.OriginAxisWorldY;
        double px = map.ToWorldX(mathX);
        double py = map.ToWorldY(mathY);

        if (showProjections && Math.Abs(py - oy) > 2.0)
        {
            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.DashedLine,
                IsDashed = true,
                X = px,
                Y = Math.Min(py, oy),
                Width = 2,
                Height = Math.Max(2, Math.Abs(oy - py)),
                ControlPoints = { new InkPoint(px, py), new InkPoint(px, oy) },
                StrokeColorHex = colorHex,
                StrokeThickness = 1.6
            });
        }
        if (showProjections && Math.Abs(px - ox) > 2.0)
        {
            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.DashedLine,
                IsDashed = true,
                X = Math.Min(px, ox),
                Y = py,
                Width = Math.Max(2, Math.Abs(ox - px)),
                Height = 2,
                ControlPoints = { new InkPoint(px, py), new InkPoint(ox, py) },
                StrokeColorHex = colorHex,
                StrokeThickness = 1.6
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
            Width = Math.Max(90, ptLabel.Length * 9.5 + 14),
            Height = 26,
            Text = ptLabel,
            FontSize = 13.5,
            ColorHex = colorHex,
            BackgroundHex = "#DDFFFFFF",
            IsBold = true
        });
        return list;
    }

    public static List<BoardElement> BuildPointMarker(
        double axisX,
        double axisY,
        double axisW,
        double axisH,
        double mathX,
        double mathY,
        string label = "M",
        string colorHex = "#FF7C3AED",
        double pxPerUnit = DefaultPxPerUnit)
    {
        return BuildPointMarker(GraphAxisMapping.FromLegacyCenter(axisX, axisY, axisW, axisH, pxPerUnit), mathX, mathY, label, colorHex);
    }

    public static List<BoardElement> BuildCurvePointMarker(
        string expr, double mathX, double axisX, double axisY, double axisW, double axisH,
        string label = "M", string colorHex = "#FF7C3AED", double pxPerUnit = DefaultPxPerUnit,
        GraphAxisMapping? mapping = null)
    {
        if (!MathExpressionEvaluator.TryEvaluate(expr, mathX, out double mathY))
            return new List<BoardElement>();
        var map = mapping ?? GraphAxisMapping.FromLegacyCenter(axisX, axisY, axisW, axisH, pxPerUnit);
        return BuildPointMarker(map, mathX, mathY, label, colorHex);
    }

    public static List<BoardElement> BuildRootsElements(
        string expr, double axisX, double axisY, double axisW, double axisH,
        double xRange = 6.0, string colorHex = "#FF0891B2", double pxPerUnit = DefaultPxPerUnit,
        GraphAxisMapping? mapping = null)
    {
        return BuildIntersectionPointsElements(expr, "0", axisX, axisY, axisW, axisH, xRange, colorHex, pxPerUnit, labelPrefix: "N", mapping: mapping);
    }

    public static List<BoardElement> BuildYInterceptElements(
        string expr, double axisX, double axisY, double axisW, double axisH,
        string colorHex = "#FF0891B2", double pxPerUnit = DefaultPxPerUnit,
        GraphAxisMapping? mapping = null)
    {
        if (!MathExpressionEvaluator.TryEvaluate(expr, 0, out double y0))
            return new List<BoardElement>();
        var map = mapping ?? GraphAxisMapping.FromLegacyCenter(axisX, axisY, axisW, axisH, pxPerUnit);
        return BuildPointMarker(map, 0, y0, "Oy", colorHex);
    }

    public static List<BoardElement> BuildSegmentBetweenPointsElements(
        double x1, double y1, double x2, double y2,
        double axisX, double axisY, double axisW, double axisH,
        string colorHex = "#FF1E40AF", bool isDashed = false, double pxPerUnit = DefaultPxPerUnit,
        GraphAxisMapping? mapping = null)
    {
        var map = mapping ?? GraphAxisMapping.FromLegacyCenter(axisX, axisY, axisW, axisH, pxPerUnit);
        double sx1 = map.ToWorldX(x1), sy1 = map.ToWorldY(y1);
        double sx2 = map.ToWorldX(x2), sy2 = map.ToWorldY(y2);
        return new List<BoardElement>
        {
            new ShapeElement
            {
                ShapeKind = isDashed ? ShapeKind.DashedLine : ShapeKind.Line,
                IsDashed = isDashed,
                X = Math.Min(sx1, sx2),
                Y = Math.Min(sy1, sy2),
                Width = Math.Max(2, Math.Abs(sx2 - sx1)),
                Height = Math.Max(2, Math.Abs(sy2 - sy1)),
                ControlPoints = { new(sx1, sy1), new(sx2, sy2) },
                StrokeColorHex = colorHex,
                StrokeThickness = 2.4
            }
        };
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
        bool showNumbers = true, bool showGridLines = true, double pxPerUnit = DefaultPxPerUnit, bool showAxisNames = true)
    {
        double w = Math.Max(220, width);
        double h = Math.Max(180, height);
        double step = Math.Clamp(pxPerUnit <= 0 ? DefaultPxPerUnit : pxPerUnit, 14.0, 96.0);
        return new List<BoardElement>
        {
            new ShapeElement
            {
                ShapeKind = ShapeKind.CoordinateAxis,
                X = axisX, Y = axisY, Width = w, Height = h,
                StrokeColorHex = "#FF1E293B", StrokeThickness = 2.2,
                ShowGridNumbers = showNumbers,
                ShowGridLines = showGridLines,
                ShowAxisNames = showAxisNames,
                AxisPixelsPerUnit = step
            }
        };
    }

    public static List<BoardElement> BuildTangentLineElements(
        string expr, double x0, double axisX, double axisY, double axisW, double axisH,
        double xRange = 6.0, string colorHex = "#FF059669", double pxPerUnit = DefaultPxPerUnit,
        GraphAxisMapping? mapping = null)
    {
        var list = new List<BoardElement>();
        if (!MathExpressionEvaluator.TryEvaluate(expr, x0, out double y0)) return list;
        const double h = 1e-4;
        if (!MathExpressionEvaluator.TryEvaluate(expr, x0 + h, out double yp) ||
            !MathExpressionEvaluator.TryEvaluate(expr, x0 - h, out double ym)) return list;

        var map = mapping ?? GraphAxisMapping.FromLegacyCenter(axisX, axisY, axisW, axisH, pxPerUnit);
        double slope = (yp - ym) / (2 * h);
        double intercept = y0 - slope * x0;

        double spanHalfX = (map.XMax - map.XMin) * 0.25;
        double lx1 = Math.Max(map.XMin, x0 - spanHalfX);
        double lx2 = Math.Min(map.XMax, x0 + spanHalfX);
        double ly1 = Math.Clamp(slope * lx1 + intercept, map.YMin, map.YMax);
        double ly2 = Math.Clamp(slope * lx2 + intercept, map.YMin, map.YMax);

        if (Math.Abs(slope) > 1e-6)
        {
            lx1 = Math.Clamp((ly1 - intercept) / slope, map.XMin, map.XMax);
            lx2 = Math.Clamp((ly2 - intercept) / slope, map.XMin, map.XMax);
        }

        double sx1 = map.ToWorldX(lx1), sy1 = map.ToWorldY(ly1);
        double sx2 = map.ToWorldX(lx2), sy2 = map.ToWorldY(ly2);
        list.Add(new ShapeElement
        {
            ShapeKind = ShapeKind.Line,
            X = Math.Min(sx1, sx2), Y = Math.Min(sy1, sy2),
            Width = Math.Max(2, Math.Abs(sx2 - sx1)), Height = Math.Max(2, Math.Abs(sy2 - sy1)),
            ControlPoints = { new(sx1, sy1), new(sx2, sy2) },
            StrokeColorHex = colorHex, StrokeThickness = 2.4
        });

        list.AddRange(BuildPointMarker(map, x0, y0, "T", colorHex));

        string eq = intercept >= 0
            ? $"y = {slope:0.##}x + {intercept:0.##}"
            : $"y = {slope:0.##}x - {Math.Abs(intercept):0.##}";
        list.Add(new TextElement
        {
            X = map.ToWorldX(x0) + 12,
            Y = map.ToWorldY(y0) + 6,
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
        string colorHex = "#FFEA580C", double pxPerUnit = DefaultPxPerUnit,
        GraphAxisMapping? mapping = null)
    {
        var list = new List<BoardElement>();
        var map = mapping ?? GraphAxisMapping.FromLegacyCenter(axisX, axisY, axisW, axisH, pxPerUnit);

        if (isVertical)
        {
            double px = map.ToWorldX(value);
            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.DashedLine, IsDashed = true,
                X = px, Y = map.AxisY + 8, Width = 2, Height = Math.Max(10, map.AxisH - 16),
                ControlPoints = { new(px, map.AxisY + 8), new(px, map.AxisY + map.AxisH - 8) },
                StrokeColorHex = colorHex, StrokeThickness = 2.0
            });
            list.Add(new TextElement
            {
                X = px + 6, Y = map.AxisY + 12, Width = 78, Height = 24,
                Text = $"x = {value:0.##}", FontSize = 13, IsBold = true,
                ColorHex = colorHex, BackgroundHex = "#EEFFFFFF"
            });
        }
        else
        {
            double py = map.ToWorldY(value);
            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.DashedLine, IsDashed = true,
                X = map.AxisX + 8, Y = py, Width = Math.Max(10, map.AxisW - 16), Height = 2,
                ControlPoints = { new(map.AxisX + 8, py), new(map.AxisX + map.AxisW - 8, py) },
                StrokeColorHex = colorHex, StrokeThickness = 2.0
            });
            list.Add(new TextElement
            {
                X = map.AxisX + 12, Y = py - 24, Width = 78, Height = 24,
                Text = $"y = {value:0.##}", FontSize = 13, IsBold = true,
                ColorHex = colorHex, BackgroundHex = "#EEFFFFFF"
            });
        }
        return list;
    }

    public static List<BoardElement> BuildIntersectionPointsElements(
        string expr1, string expr2, double axisX, double axisY, double axisW, double axisH,
        double xRange = 6.0, string colorHex = "#FF7C3AED", double pxPerUnit = DefaultPxPerUnit, string labelPrefix = "I",
        GraphAxisMapping? mapping = null)
    {
        var list = new List<BoardElement>();
        var map = mapping ?? GraphAxisMapping.FromLegacyCenter(axisX, axisY, axisW, axisH, pxPerUnit);
        double minX = map.UseExplicitBounds ? map.XMin : -Math.Min(xRange, (axisW * 0.5 - 14) / map.LegacyPxPerUnit);
        double maxX = map.UseExplicitBounds ? map.XMax : Math.Min(xRange, (axisW * 0.5 - 14) / map.LegacyPxPerUnit);
        int steps = 240;
        double dx = (maxX - minX) / steps;
        double prevX = minX;
        double? prevDiff = Diff(expr1, expr2, prevX);
        double? lastFoundX = null;
        int found = 0;

        for (int i = 1; i <= steps && found < 6; i++)
        {
            double curX = minX + i * dx;
            double? curDiff = Diff(expr1, expr2, curX);
            if (prevDiff.HasValue && curDiff.HasValue && Math.Abs(prevDiff.Value) < 1e4 && Math.Abs(curDiff.Value) < 1e4)
            {
                if (prevDiff.Value * curDiff.Value <= 0)
                {
                    double lo = prevX, hi = curX, fLo = prevDiff.Value;
                    for (int k = 0; k < 22; k++)
                    {
                        double mid = (lo + hi) * 0.5;
                        double? fm = Diff(expr1, expr2, mid);
                        if (!fm.HasValue) break;
                        if (Math.Abs(fLo) < 1e-12) { hi = lo; break; }
                        if (fLo * fm.Value <= 0) hi = mid;
                        else { lo = mid; fLo = fm.Value; }
                    }
                    double rx = (lo + hi) * 0.5;
                    if (!lastFoundX.HasValue || Math.Abs(rx - lastFoundX.Value) > Math.Max(dx * 0.6, 1e-3))
                    {
                        if (Math.Abs(rx) < 1e-6) rx = 0;
                        if (MathExpressionEvaluator.TryEvaluate(expr1, rx, out double ry))
                        {
                            if (Math.Abs(ry) < 1e-6) ry = 0;
                            lastFoundX = rx;
                            found++;
                            list.AddRange(BuildPointMarker(map, rx, ry, $"{labelPrefix}{found}", colorHex));
                        }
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
        double xRange = 6.0, string colorHex = "#FFDC2626", double pxPerUnit = DefaultPxPerUnit,
        GraphAxisMapping? mapping = null)
    {
        var list = new List<BoardElement>();
        var map = mapping ?? GraphAxisMapping.FromLegacyCenter(axisX, axisY, axisW, axisH, pxPerUnit);
        double minX = map.UseExplicitBounds ? map.XMin : -Math.Min(xRange, (axisW * 0.5 - 14) / map.LegacyPxPerUnit);
        double maxX = map.UseExplicitBounds ? map.XMax : Math.Min(xRange, (axisW * 0.5 - 14) / map.LegacyPxPerUnit);
        int steps = 200;
        double dx = (maxX - minX) / steps;
        const double h = 1e-4;
        double? prevD = Deriv(expr, minX, h);
        double prevX = minX;
        int found = 0;

        for (int i = 1; i <= steps && found < 6; i++)
        {
            double curX = minX + i * dx;
            double? curD = Deriv(expr, curX, h);
            if (prevD.HasValue && curD.HasValue && Math.Abs(prevD.Value) < 1e4 && Math.Abs(curD.Value) < 1e4)
            {
                if (prevD.Value * curD.Value < 0)
                {
                    double ex = (prevX + curX) * 0.5;
                    if (MathExpressionEvaluator.TryEvaluate(expr, ex, out double ey))
                    {
                        string lbl = prevD.Value > 0 ? "CĐ" : "CT";
                        found++;
                        list.AddRange(BuildPointMarker(map, ex, ey, lbl, colorHex));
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
        string colorHex = "#553B82F6", double pxPerUnit = DefaultPxPerUnit,
        GraphAxisMapping? mapping = null)
    {
        var list = new List<BoardElement>();
        if (a > b) (a, b) = (b, a);
        var map = mapping ?? GraphAxisMapping.FromLegacyCenter(axisX, axisY, axisW, axisH, pxPerUnit);
        double oy = map.OriginAxisWorldY;
        int bars = 26;
        double dx = (b - a) / bars;
        double area = 0;

        for (int i = 0; i <= bars; i++)
        {
            double ux = a + i * dx;
            if (!MathExpressionEvaluator.TryEvaluate(expr, ux, out double uy)) continue;
            if (i < bars && MathExpressionEvaluator.TryEvaluate(expr, ux + dx * 0.5, out double um))
                area += um * dx;

            double clampedY = Math.Clamp(uy, map.YMin, map.YMax);
            double px = map.ToWorldX(ux);
            double py = map.ToWorldY(clampedY);
            if (Math.Abs(py - oy) < 2) continue;

            list.Add(new ShapeElement
            {
                ShapeKind = ShapeKind.Line,
                X = px, Y = Math.Min(py, oy),
                Width = 2, Height = Math.Max(2, Math.Abs(oy - py)),
                ControlPoints = { new(px, oy), new(px, py) },
                StrokeColorHex = colorHex, StrokeThickness = Math.Max(2, (b - a) * map.PxPerUnitX / bars * 0.65)
            });
        }

        double midX = (a + b) * 0.5;
        list.Add(new TextElement
        {
            X = map.ToWorldX(midX) - 36,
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

    private static void SampleAndPlotCurveMapped(
        List<BoardElement> elements,
        string functionExpression,
        GraphAxisMapping map,
        double minUnitsX, double maxUnitsX, double minUnitsY, double maxUnitsY,
        string curveColorHex, double curveThickness, bool isDashed = false)
    {
        var currentSegment = new List<InkPoint>();
        int samples = 240;
        double padY = Math.Max(0.4, (maxUnitsY - minUnitsY) * 0.04);
        for (int i = 0; i <= samples; i++)
        {
            double ux = minUnitsX + ((maxUnitsX - minUnitsX) * i / samples);
            if (MathExpressionEvaluator.TryEvaluate(functionExpression, ux, out double uy) &&
                uy >= minUnitsY - padY && uy <= maxUnitsY + padY)
            {
                double px = map.ToWorldX(ux);
                double py = map.ToWorldY(uy);

                if (currentSegment.Count > 0 && Math.Abs(py - currentSegment[^1].Y) > map.AxisH * 0.45)
                {
                    FlushCurveSegment(elements, currentSegment, curveColorHex, curveThickness, isDashed);
                    currentSegment = new List<InkPoint>();
                }
                currentSegment.Add(new InkPoint(px, py));
            }
            else if (currentSegment.Count > 0)
            {
                FlushCurveSegment(elements, currentSegment, curveColorHex, curveThickness, isDashed);
                currentSegment = new List<InkPoint>();
            }
        }
        FlushCurveSegment(elements, currentSegment, curveColorHex, curveThickness, isDashed);
    }

    private static void FlushCurveSegment(List<BoardElement> output, List<InkPoint> pts, string colorHex, double thickness, bool isDashed = false)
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
            StrokeThickness = thickness,
            IsDashed = isDashed
        });
    }
}
