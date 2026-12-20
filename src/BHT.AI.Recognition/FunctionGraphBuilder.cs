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
    public static List<BoardElement> BuildGraphElements(
        string functionExpression,
        double worldX,
        double worldY,
        double width = 460,
        double height = 380,
        double xRange = 6.0,
        string curveColorHex = "#FFDC2626",
        double curveThickness = 3.2)
    {
        var elements = new List<BoardElement>();
        double w = Math.Max(220, width);
        double h = Math.Max(180, height);
        double ox = worldX + w * 0.5;
        double oy = worldY + h * 0.5;

        // 1. Coordinate Axis Oxy
        var axis = new ShapeElement
        {
            ShapeKind = ShapeKind.CoordinateAxis,
            X = worldX,
            Y = worldY,
            Width = w,
            Height = h,
            StrokeColorHex = "#FF1E293B",
            StrokeThickness = 2.2,
            ShowGridNumbers = true
        };
        elements.Add(axis);

        // 2. Sample points using same 32px-per-unit scale as CoordinateAxis
        const double pxPerUnit = 32.0;
        double maxUnitsX = Math.Min(xRange, (w * 0.5 - 16) / pxPerUnit);
        double maxUnitsY = (h * 0.5 - 16) / pxPerUnit;

        var currentSegment = new List<InkPoint>();
        int samples = 180;
        for (int i = 0; i <= samples; i++)
        {
            double ux = -maxUnitsX + (2.0 * maxUnitsX * i / samples);
            if (MathExpressionEvaluator.TryEvaluate(functionExpression, ux, out double uy) &&
                Math.Abs(uy) <= maxUnitsY + 0.6)
            {
                double px = ox + ux * pxPerUnit;
                double py = oy - uy * pxPerUnit;

                // Break segment if vertical jump indicates asymptote (e.g. y = 1/x or tan(x))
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

        // 3. Equation Label
        string displayEq = functionExpression.Contains('=') ? functionExpression.Trim() : $"y = {functionExpression.Trim()}";
        elements.Add(new TextElement
        {
            X = worldX + 12,
            Y = worldY + 8,
            Width = Math.Max(180, displayEq.Length * 13 + 24),
            Height = 36,
            Text = displayEq,
            FontFamily = "Cambria Math",
            FontSize = 20,
            ColorHex = curveColorHex,
            BackgroundHex = "#EEFFFFFF",
            IsBold = true
        });

        return elements;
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
