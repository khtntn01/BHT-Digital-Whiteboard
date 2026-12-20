using BHT.AI.Handwriting;
using BHT.Core.Canvas;
using BHT.Core.Models;

namespace BHT.AI.Recognition;

public sealed record RecognizedMathResult(string Latex, string PlainText, double Confidence);

public sealed class MathExpressionRecognizer
{
    private readonly VietnameseHandwritingRecognizer _inkRecognizer = new();

    public async Task<RecognizedMathResult> RecognizeToLatexAsync(IReadOnlyList<StrokeData> strokes)
    {
        var valid = strokes.Where(s => s.Points.Count > 0).ToList();
        if (valid.Count == 0)
            return new RecognizedMathResult(string.Empty, string.Empty, 0);

        // 1. Check for horizontal fraction bar with numerator above and denominator below
        var fractionBar = FindFractionBar(valid);
        if (fractionBar != null)
        {
            var fb = fractionBar.Bounds;
            var numeratorStrokes = valid.Where(s =>
                s.Id != fractionBar.Id &&
                s.Bounds.CenterY < fb.Y &&
                s.Bounds.CenterX >= fb.X - 20 &&
                s.Bounds.CenterX <= fb.Right + 20).ToList();

            var denominatorStrokes = valid.Where(s =>
                s.Id != fractionBar.Id &&
                s.Bounds.CenterY > fb.Bottom &&
                s.Bounds.CenterX >= fb.X - 20 &&
                s.Bounds.CenterX <= fb.Right + 20).ToList();

            if (numeratorStrokes.Count > 0 && denominatorStrokes.Count > 0)
            {
                string numText = await RecognizeSimpleExpressionAsync(numeratorStrokes);
                string denText = await RecognizeSimpleExpressionAsync(denominatorStrokes);
                string latexFrac = $@"\frac{{{numText}}}{{{denText}}}";
                return new RecognizedMathResult(latexFrac, $"({numText})/({denText})", 0.86);
            }
        }

        // 2. Check for square root radical enclosing inner expression
        var radical = FindSquareRootRadical(valid);
        if (radical != null)
        {
            var rb = radical.Bounds;
            var inside = valid.Where(s =>
                s.Id != radical.Id &&
                s.Bounds.X >= rb.X + rb.Width * 0.15 &&
                s.Bounds.Right <= rb.Right + 25 &&
                s.Bounds.CenterY >= rb.Y).ToList();

            if (inside.Count > 0)
            {
                string inner = await RecognizeSimpleExpressionAsync(inside);
                return new RecognizedMathResult($@"\sqrt{{{inner}}}", $"sqrt({inner})", 0.85);
            }
        }

        // 3. Recognize linear expression + superscript exponents + LaTeX normalization
        string raw = await RecognizeSimpleExpressionAsync(valid);
        string latex = NormalizePlainMathToLatex(raw);
        return new RecognizedMathResult(latex, raw, 0.80);
    }

    private async Task<string> RecognizeSimpleExpressionAsync(IReadOnlyList<StrokeData> strokes)
    {
        string text = await _inkRecognizer.RecognizeAsync(strokes);
        if (string.IsNullOrWhiteSpace(text))
            return "x";
        return text.Trim();
    }

    public static string NormalizePlainMathToLatex(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        string s = input.Trim()
            .Replace("×", @"\times ")
            .Replace("÷", @"\div ")
            .Replace("≠", @"\neq ")
            .Replace("≤", @"\leq ")
            .Replace("≥", @"\geq ")
            .Replace("±", @"\pm ")
            .Replace("π", @"\pi ")
            .Replace("Δ", @"\Delta ")
            .Replace("²", "^2")
            .Replace("³", "^3");

        // Convert simple "a/b" into \frac{a}{b}
        var slashParts = s.Split('/');
        if (slashParts.Length == 2 && !string.IsNullOrWhiteSpace(slashParts[0]) && !string.IsNullOrWhiteSpace(slashParts[1]))
        {
            return $@"\frac{{{slashParts[0].Trim()}}}{{{slashParts[1].Trim()}}}";
        }
        return s;
    }

    private static StrokeData? FindFractionBar(IReadOnlyList<StrokeData> strokes)
    {
        foreach (var s in strokes)
        {
            var b = s.Bounds;
            if (b.Width < 28) continue;
            double chord = s.Points[0].DistanceTo(s.Points[^1]);
            double len = StrokeMath.PolylineLength(s.Points);
            if (len > 20 && chord / len > 0.90 && b.Height < b.Width * 0.25)
                return s;
        }
        return null;
    }

    private static StrokeData? FindSquareRootRadical(IReadOnlyList<StrokeData> strokes)
    {
        foreach (var s in strokes)
        {
            var b = s.Bounds;
            if (b.Width > 35 && b.Height > 22 && s.Points.Count >= 4)
            {
                // Radical starts bottom-left-ish, dips down, rises to top-left, then extends right horizontally
                var first = s.Points[0];
                var last = s.Points[^1];
                if (last.X > first.X + b.Width * 0.65 && last.Y < b.Y + b.Height * 0.35)
                {
                    bool hasDip = s.Points.Any(p => p.Y > b.Y + b.Height * 0.72 && p.X < b.X + b.Width * 0.45);
                    if (hasDip) return s;
                }
            }
        }
        return null;
    }
}
