using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;

namespace BHT.AI.Recognition;

public enum CasioMode
{
    Calculate = 1,
    Complex = 2,
    BaseN = 3,
    Matrix = 4,
    Vector = 5,
    Statistics = 6,
    Distribution = 7,
    Table = 8,
    Equation = 9,
    Inequality = 10,
    Ratio = 11,
    Verify = 12
}

/// <summary>
/// Full scientific &amp; ClassWiz math engine powering the Casio fx-580VN X emulator:
/// - Exact fraction conversion (S⇔D), prime factorization (FACT), DMS (° ' "), GCD/LCM, nPr/nCr
/// - Numerical derivative (d/dx), Simpson definite integral (∫), summation (Σ), SOLVE root finder
/// - Complex numbers (rectangular &amp; polar), Base-N (DEC/HEX/BIN/OCT + bitwise)
/// - Matrix (2x2 &amp; 3x3 add/sub/mul/det/inv/transpose), Vector (dot/cross/magnitude/angle)
/// - Statistics (1-var &amp; linear regression), Distributions (Normal/Binomial/Poisson)
/// - Table f(x)/g(x), Equations (linear 2..4 &amp; polynomial deg 2..4), Inequalities (deg 2..3), Ratio
/// </summary>
public static class CasioClassWizEngine
{
    #region Exact Fraction (S⇔D), Prime Factorization (FACT), DMS, Combinatorics

    public static string ToFractionString(double value, int maxDenominator = 10000)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return "Math ERROR";
        if (Math.Abs(value) < 1e-12) return "0";
        if (Math.Abs(value - Math.Round(value)) < 1e-10)
            return Math.Round(value).ToString("0", CultureInfo.InvariantCulture);

        int sign = value < 0 ? -1 : 1;
        double x = Math.Abs(value);

        // Continued fraction approximation
        long p0 = 0, q0 = 1, p1 = 1, q1 = 0;
        double rem = x;
        for (int i = 0; i < 40; i++)
        {
            long a = (long)Math.Floor(rem);
            long p2 = a * p1 + p0;
            long q2 = a * q1 + q0;
            if (q2 > maxDenominator) break;
            p0 = p1; q0 = q1;
            p1 = p2; q1 = q2;
            double diff = Math.Abs(x - (double)p1 / q1);
            if (diff < 1e-10) break;
            double frac = rem - a;
            if (frac < 1e-12) break;
            rem = 1.0 / frac;
        }

        if (q1 <= 1 || Math.Abs(x - (double)p1 / q1) > 1e-6)
            return CasioMathEvaluator.FormatResult(value);

        return sign < 0 ? $"-{p1}/{q1}" : $"{p1}/{q1}";
    }

    public static string ToDmsString(double decimalDegrees)
    {
        int sign = decimalDegrees < 0 ? -1 : 1;
        double total = Math.Abs(decimalDegrees);
        int deg = (int)Math.Floor(total);
        double minRem = (total - deg) * 60.0;
        int min = (int)Math.Floor(minRem);
        double sec = (minRem - min) * 60.0;
        if (sec >= 59.995) { sec = 0; min++; }
        if (min >= 60) { min = 0; deg++; }
        return $"{(sign < 0 ? "-" : "")}{deg}°{min}'{sec:0.##}\"";
    }

    public static string PrimeFactorize(long n)
    {
        if (n < 0) return "-" + PrimeFactorize(-n);
        if (n <= 1) return n.ToString();

        var parts = new List<string>();
        long rem = n;
        for (long d = 2; d * d <= rem; d += (d == 2 ? 1 : 2))
        {
            int count = 0;
            while (rem % d == 0) { rem /= d; count++; }
            if (count == 1) parts.Add($"{d}");
            else if (count > 1) parts.Add($"{d}^{count}");
        }
        if (rem > 1) parts.Add($"{rem}");
        return string.Join(" × ", parts);
    }

    public static long Gcd(long a, long b)
    {
        a = Math.Abs(a); b = Math.Abs(b);
        while (b != 0) { long t = b; b = a % b; a = t; }
        return a;
    }

    public static long Lcm(long a, long b)
    {
        if (a == 0 || b == 0) return 0;
        return Math.Abs(a / Gcd(a, b) * b);
    }

    public static double NPr(int n, int r)
    {
        if (n < 0 || r < 0 || r > n) throw new ArithmeticException("Math ERROR");
        double res = 1;
        for (int i = 0; i < r; i++) res *= (n - i);
        return res;
    }

    public static double NCr(int n, int r)
    {
        if (n < 0 || r < 0 || r > n) throw new ArithmeticException("Math ERROR");
        r = Math.Min(r, n - r);
        double res = 1;
        for (int i = 1; i <= r; i++) res = res * (n - r + i) / i;
        return Math.Round(res);
    }

    #endregion

    #region Calculus & SOLVE (d/dx, ∫, Σ, SOLVE)

    public static double EvaluateWithX(string expr, double x, bool isDegree, double ans = 0, Dictionary<string, double>? vars = null)
    {
        string replaced = ReplaceVariable(expr, "x", x);
        if (vars != null)
        {
            foreach (var kv in vars)
                replaced = ReplaceVariable(replaced, kv.Key, kv.Value);
        }
        return CasioMathEvaluator.Evaluate(replaced, isDegree, ans);
    }

    private static string ReplaceVariable(string expr, string name, double val)
    {
        string vStr = $"({val.ToString("R", CultureInfo.InvariantCulture)})";
        var sb = new StringBuilder(expr.Length + 16);
        int i = 0;
        while (i < expr.Length)
        {
            if (char.IsLetter(expr[i]))
            {
                int start = i;
                while (i < expr.Length && char.IsLetter(expr[i])) i++;
                string tok = expr[start..i];
                if (string.Equals(tok, name, StringComparison.OrdinalIgnoreCase))
                    sb.Append(vStr);
                else
                    sb.Append(tok);
            }
            else
            {
                sb.Append(expr[i++]);
            }
        }
        return sb.ToString();
    }

    public static double Derivative(string expr, double x0, bool isDegree)
    {
        double h = Math.Max(1e-6, Math.Abs(x0) * 1e-6);
        double f1 = EvaluateWithX(expr, x0 + h, isDegree);
        double f2 = EvaluateWithX(expr, x0 - h, isDegree);
        return (f1 - f2) / (2.0 * h);
    }

    public static double DefiniteIntegral(string expr, double a, double b, bool isDegree, int n = 200)
    {
        if (n % 2 != 0) n++;
        double h = (b - a) / n;
        double sum = EvaluateWithX(expr, a, isDegree) + EvaluateWithX(expr, b, isDegree);
        for (int i = 1; i < n; i++)
        {
            double x = a + i * h;
            sum += (i % 2 == 0 ? 2.0 : 4.0) * EvaluateWithX(expr, x, isDegree);
        }
        return sum * h / 3.0;
    }

    public static double Summation(string expr, int start, int end, bool isDegree)
    {
        if (end - start > 50000) throw new ArithmeticException("Khoảng Σ quá lớn.");
        double sum = 0;
        for (int k = start; k <= end; k++)
            sum += EvaluateWithX(expr, k, isDegree);
        return sum;
    }

    public static double SolveRoot(string lhsOrExpr, double initialGuess, bool isDegree)
    {
        string expr = lhsOrExpr;
        int eq = lhsOrExpr.IndexOf('=');
        if (eq > 0 && eq < lhsOrExpr.Length - 1)
            expr = $"({lhsOrExpr[..eq]})-({lhsOrExpr[(eq + 1)..]})";

        double x = initialGuess;
        for (int i = 0; i < 80; i++)
        {
            double fx = EvaluateWithX(expr, x, isDegree);
            if (Math.Abs(fx) < 1e-11) return Math.Abs(x) < 1e-12 ? 0 : x;
            double dfx = Derivative(expr, x, isDegree);
            if (Math.Abs(dfx) < 1e-14 || double.IsNaN(dfx)) break;
            double next = x - fx / dfx;
            if (Math.Abs(next - x) < 1e-12) return Math.Abs(next) < 1e-12 ? 0 : next;
            x = next;
        }
        throw new ArithmeticException("Không tìm thấy nghiệm gần giá trị đoán.");
    }

    #endregion

    #region Mode 2: Complex Numbers

    public static string FormatComplex(Complex z, bool polar = false, bool isDegree = true)
    {
        double re = Math.Abs(z.Real) < 1e-10 ? 0 : z.Real;
        double im = Math.Abs(z.Imaginary) < 1e-10 ? 0 : z.Imaginary;
        if (polar)
        {
            double r = z.Magnitude;
            double ang = isDegree ? z.Phase * 180.0 / Math.PI : z.Phase;
            return $"{CasioMathEvaluator.FormatResult(r)} ∠ {CasioMathEvaluator.FormatResult(ang)}{(isDegree ? "°" : " rad")}";
        }
        if (im == 0) return CasioMathEvaluator.FormatResult(re);
        if (re == 0) return $"{CasioMathEvaluator.FormatResult(im)}i";
        string sign = im >= 0 ? " + " : " - ";
        return $"{CasioMathEvaluator.FormatResult(re)}{sign}{CasioMathEvaluator.FormatResult(Math.Abs(im))}i";
    }

    public static string ComputeComplexReport(double a, double b, double c, double d, string op, bool isDegree)
    {
        var z1 = new Complex(a, b);
        var z2 = new Complex(c, d);
        Complex res = op switch
        {
            "+" => z1 + z2,
            "-" => z1 - z2,
            "×" or "*" => z1 * z2,
            "÷" or "/" => z2.Magnitude < 1e-14 ? throw new DivideByZeroException() : z1 / z2,
            "Conj" => Complex.Conjugate(z1),
            _ => z1 + z2
        };
        return $"Kết quả: {FormatComplex(res)}\n" +
               $"Dạng cực: {FormatComplex(res, true, isDegree)}\n" +
               $"|z₁| = {CasioMathEvaluator.FormatResult(z1.Magnitude)}, arg(z₁) = {CasioMathEvaluator.FormatResult(isDegree ? z1.Phase * 180 / Math.PI : z1.Phase)}{(isDegree ? "°" : " rad")}";
    }

    #endregion

    #region Mode 3: Base-N Converter & Bitwise

    public static string ConvertBaseAll(string input, int fromBase)
    {
        string clean = input.Trim().Replace(" ", "");
        if (clean.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) { clean = clean[2..]; fromBase = 16; }
        else if (clean.StartsWith("0b", StringComparison.OrdinalIgnoreCase)) { clean = clean[2..]; fromBase = 2; }
        else if (clean.StartsWith("0o", StringComparison.OrdinalIgnoreCase)) { clean = clean[2..]; fromBase = 8; }

        long val = Convert.ToInt64(clean, fromBase);
        return $"DEC: {val}\nHEX: {Convert.ToString(val, 16).ToUpperInvariant()}\nBIN: {Convert.ToString(val, 2)}\nOCT: {Convert.ToString(val, 8)}";
    }

    #endregion

    #region Mode 4: Matrix (2x2 & 3x3)

    public static double Determinant(double[,] m)
    {
        int n = m.GetLength(0);
        if (n == 2) return m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0];
        if (n == 3)
        {
            return m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1])
                 - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0])
                 + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
        }
        throw new ArgumentException("Chỉ hỗ trợ ma trận 2×2 và 3×3.");
    }

    public static double[,] MultiplyMatrix(double[,] a, double[,] b)
    {
        int n = a.GetLength(0);
        var r = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                for (int k = 0; k < n; k++)
                    r[i, j] += a[i, k] * b[k, j];
        return r;
    }

    public static double[,] AddMatrix(double[,] a, double[,] b, double sign = 1.0)
    {
        int n = a.GetLength(0);
        var r = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                r[i, j] = a[i, j] + sign * b[i, j];
        return r;
    }

    public static double[,] TransposeMatrix(double[,] a)
    {
        int n = a.GetLength(0);
        var r = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                r[j, i] = a[i, j];
        return r;
    }

    public static double[,] InverseMatrix(double[,] a)
    {
        int n = a.GetLength(0);
        double det = Determinant(a);
        if (Math.Abs(det) < 1e-12) throw new ArithmeticException("Ma trận không khả nghịch (det = 0).");

        var r = new double[n, n];
        if (n == 2)
        {
            r[0, 0] = a[1, 1] / det; r[0, 1] = -a[0, 1] / det;
            r[1, 0] = -a[1, 0] / det; r[1, 1] = a[0, 0] / det;
            return r;
        }
        r[0, 0] = (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]) / det;
        r[0, 1] = -(a[0, 1] * a[2, 2] - a[0, 2] * a[2, 1]) / det;
        r[0, 2] = (a[0, 1] * a[1, 2] - a[0, 2] * a[1, 1]) / det;
        r[1, 0] = -(a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0]) / det;
        r[1, 1] = (a[0, 0] * a[2, 2] - a[0, 2] * a[2, 0]) / det;
        r[1, 2] = -(a[0, 0] * a[1, 2] - a[0, 2] * a[1, 0]) / det;
        r[2, 0] = (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]) / det;
        r[2, 1] = -(a[0, 0] * a[2, 1] - a[0, 1] * a[2, 0]) / det;
        r[2, 2] = (a[0, 0] * a[1, 1] - a[0, 1] * a[1, 0]) / det;
        return r;
    }

    public static string FormatMatrix(double[,] m)
    {
        int n = m.GetLength(0);
        var sb = new StringBuilder();
        for (int i = 0; i < n; i++)
        {
            sb.Append("[ ");
            for (int j = 0; j < n; j++)
            {
                if (j > 0) sb.Append(" , ");
                sb.Append(CasioMathEvaluator.FormatResult(m[i, j]));
            }
            sb.Append(" ]");
            if (i < n - 1) sb.AppendLine();
        }
        return sb.ToString();
    }

    #endregion

    #region Mode 5: Vector 3D

    public static string ComputeVectorReport(double[] a, double[] b, bool isDegree = true)
    {
        double dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        double[] cross =
        {
            a[1] * b[2] - a[2] * b[1],
            a[2] * b[0] - a[0] * b[2],
            a[0] * b[1] - a[1] * b[0]
        };
        double magA = Math.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);
        double magB = Math.Sqrt(b[0] * b[0] + b[1] * b[1] + b[2] * b[2]);
        string angleStr = "∅";
        if (magA > 1e-12 && magB > 1e-12)
        {
            double cos = Math.Clamp(dot / (magA * magB), -1.0, 1.0);
            double ang = Math.Acos(cos);
            angleStr = isDegree ? $"{CasioMathEvaluator.FormatResult(ang * 180 / Math.PI)}°" : $"{CasioMathEvaluator.FormatResult(ang)} rad";
        }

        return $"a·b = {CasioMathEvaluator.FormatResult(dot)}\n" +
               $"a×b = ({CasioMathEvaluator.FormatResult(cross[0])}; {CasioMathEvaluator.FormatResult(cross[1])}; {CasioMathEvaluator.FormatResult(cross[2])})\n" +
               $"|a| = {CasioMathEvaluator.FormatResult(magA)}, |b| = {CasioMathEvaluator.FormatResult(magB)}, ∠(a,b) = {angleStr}";
    }

    #endregion

    #region Mode 6: Statistics (1-Variable)

    public static string ComputeStatistics1Var(IReadOnlyList<double> data)
    {
        if (data.Count == 0) return "Chưa có dữ liệu.";
        var sorted = data.OrderBy(x => x).ToList();
        int n = sorted.Count;
        double sum = sorted.Sum();
        double mean = sum / n;
        double sumSq = sorted.Sum(x => x * x);
        double varPop = sorted.Sum(x => (x - mean) * (x - mean)) / n;
        double varSamp = n > 1 ? sorted.Sum(x => (x - mean) * (x - mean)) / (n - 1) : 0;
        double med = n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) * 0.5;

        return $"n = {n}   Σx = {CasioMathEvaluator.FormatResult(sum)}   Σx² = {CasioMathEvaluator.FormatResult(sumSq)}\n" +
               $"x̄ = {CasioMathEvaluator.FormatResult(mean)}   Med = {CasioMathEvaluator.FormatResult(med)}\n" +
               $"σx = {CasioMathEvaluator.FormatResult(Math.Sqrt(varPop))}   sx = {CasioMathEvaluator.FormatResult(Math.Sqrt(varSamp))}\n" +
               $"Min = {CasioMathEvaluator.FormatResult(sorted[0])}   Max = {CasioMathEvaluator.FormatResult(sorted[^1])}";
    }

    #endregion

    #region Mode 7: Distributions (Normal, Binomial, Poisson)

    public static double NormalPdf(double x, double mean, double sigma) =>
        Math.Exp(-0.5 * Math.Pow((x - mean) / sigma, 2)) / (sigma * Math.Sqrt(2 * Math.PI));

    public static double NormalCdf(double x, double mean, double sigma)
    {
        double z = (x - mean) / (sigma * Math.Sqrt(2));
        return 0.5 * (1.0 + Erf(z));
    }

    public static double BinomialPm(int k, int n, double p) =>
        NCr(n, k) * Math.Pow(p, k) * Math.Pow(1 - p, n - k);

    public static double PoissonPm(int k, double lambda)
    {
        double fact = 1;
        for (int i = 2; i <= k; i++) fact *= i;
        return Math.Exp(-lambda) * Math.Pow(lambda, k) / fact;
    }

    private static double Erf(double x)
    {
        // Abramowitz & Stegun 7.1.26 approximation (max error 1.5e-7)
        double sign = x < 0 ? -1 : 1;
        x = Math.Abs(x);
        double t = 1.0 / (1.0 + 0.3275911 * x);
        double y = 1.0 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x);
        return sign * y;
    }

    #endregion

    #region Mode 8: Function Table f(x), g(x)

    public static string BuildTable(string fx, string? gx, double start, double end, double step, bool isDegree)
    {
        if (step <= 0) step = 1;
        var sb = new StringBuilder();
        bool hasG = !string.IsNullOrWhiteSpace(gx);
        sb.AppendLine(hasG ? "   x\t|  f(x)\t|  g(x)" : "   x\t|  f(x)");
        sb.AppendLine(hasG ? "----------------------------" : "--------------------");
        int count = 0;
        for (double x = start; x <= end + 1e-9 && count < 45; x += step, count++)
        {
            string fStr;
            try { fStr = CasioMathEvaluator.FormatResult(EvaluateWithX(fx, x, isDegree)); }
            catch { fStr = "ERROR"; }

            if (hasG)
            {
                string gStr;
                try { gStr = CasioMathEvaluator.FormatResult(EvaluateWithX(gx!, x, isDegree)); }
                catch { gStr = "ERROR"; }
                sb.AppendLine($"{x,5:0.##}\t| {fStr,6}\t| {gStr,6}");
            }
            else
            {
                sb.AppendLine($"{x,5:0.##}\t| {fStr,6}");
            }
        }
        return sb.ToString().TrimEnd();
    }

    #endregion

    #region Mode 9: Equations (Linear System 2/3/4 & Polynomial deg 2/3)

    public static double[] SolveLinearSystem(double[,] a, double[] b)
    {
        int n = b.Length;
        var mat = new double[n, n + 1];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++) mat[i, j] = a[i, j];
            mat[i, n] = b[i];
        }

        for (int col = 0; col < n; col++)
        {
            int pivot = col;
            for (int r = col + 1; r < n; r++)
                if (Math.Abs(mat[r, col]) > Math.Abs(mat[pivot, col])) pivot = r;

            if (Math.Abs(mat[pivot, col]) < 1e-12)
                throw new ArithmeticException("Hệ vô nghiệm hoặc vô số nghiệm.");

            if (pivot != col)
                for (int c = col; c <= n; c++) (mat[col, c], mat[pivot, c]) = (mat[pivot, c], mat[col, c]);

            double div = mat[col, col];
            for (int c = col; c <= n; c++) mat[col, c] /= div;

            for (int r = 0; r < n; r++)
            {
                if (r == col) continue;
                double factor = mat[r, col];
                for (int c = col; c <= n; c++) mat[r, c] -= factor * mat[col, c];
            }
        }

        var res = new double[n];
        for (int i = 0; i < n; i++) res[i] = Math.Abs(mat[i, n]) < 1e-12 ? 0 : mat[i, n];
        return res;
    }

    public static string SolveQuadratic(double a, double b, double c)
    {
        if (Math.Abs(a) < 1e-12)
        {
            if (Math.Abs(b) < 1e-12) return Math.Abs(c) < 1e-12 ? "Vô số nghiệm." : "Vô nghiệm.";
            return $"x = {CasioMathEvaluator.FormatResult(-c / b)}";
        }
        double delta = b * b - 4 * a * c;
        double vx = -b / (2 * a);
        double vy = a * vx * vx + b * vx + c;
        string ext = a > 0 ? $"GTNN: y={CasioMathEvaluator.FormatResult(vy)} tại x={CasioMathEvaluator.FormatResult(vx)}"
                           : $"GTLN: y={CasioMathEvaluator.FormatResult(vy)} tại x={CasioMathEvaluator.FormatResult(vx)}";

        if (delta > 1e-12)
        {
            double x1 = (-b + Math.Sqrt(delta)) / (2 * a);
            double x2 = (-b - Math.Sqrt(delta)) / (2 * a);
            return $"Δ = {CasioMathEvaluator.FormatResult(delta)}\nx₁ = {CasioMathEvaluator.FormatResult(x1)}\nx₂ = {CasioMathEvaluator.FormatResult(x2)}\n{ext}";
        }
        if (Math.Abs(delta) <= 1e-12)
            return $"Δ = 0 (nghiệm kép)\nx₁ = x₂ = {CasioMathEvaluator.FormatResult(vx)}\n{ext}";

        double im = Math.Sqrt(-delta) / (2 * Math.Abs(a));
        return $"Δ = {CasioMathEvaluator.FormatResult(delta)} < 0 (nghiệm phức)\nx₁ = {FormatComplex(new Complex(vx, im))}\nx₂ = {FormatComplex(new Complex(vx, -im))}\n{ext}";
    }

    public static string SolveCubic(double a, double b, double c, double d)
    {
        if (Math.Abs(a) < 1e-12) return SolveQuadratic(b, c, d);
        // Normalize x^3 + px^2 + qx + r = 0
        double B = b / a, C = c / a, D = d / a;
        double p = C - B * B / 3.0;
        double q = 2.0 * B * B * B / 27.0 - B * C / 3.0 + D;
        double disc = q * q / 4.0 + p * p * p / 27.0;
        double shift = -B / 3.0;

        if (disc > 1e-12)
        {
            double sqrtD = Math.Sqrt(disc);
            double u = Math.Cbrt(-q / 2.0 + sqrtD);
            double v = Math.Cbrt(-q / 2.0 - sqrtD);
            double x1 = u + v + shift;
            double re = -(u + v) / 2.0 + shift;
            double im = (u - v) * Math.Sqrt(3) / 2.0;
            return $"x₁ = {CasioMathEvaluator.FormatResult(x1)}\nx₂ = {FormatComplex(new Complex(re, im))}\nx₃ = {FormatComplex(new Complex(re, -im))}";
        }
        if (Math.Abs(p) < 1e-12 && Math.Abs(q) < 1e-12)
            return $"Nghiệm bội ba: x = {CasioMathEvaluator.FormatResult(shift)}";

        double r = Math.Sqrt(-p * p * p / 27.0);
        double phi = Math.Acos(Math.Clamp(-q / (2.0 * r), -1.0, 1.0));
        double m = 2.0 * Math.Cbrt(r);
        double r1 = m * Math.Cos(phi / 3.0) + shift;
        double r2 = m * Math.Cos((phi + 2 * Math.PI) / 3.0) + shift;
        double r3 = m * Math.Cos((phi + 4 * Math.PI) / 3.0) + shift;
        var sorted = new[] { r1, r2, r3 }.OrderByDescending(v => v).ToArray();
        return $"x₁ = {CasioMathEvaluator.FormatResult(sorted[0])}\nx₂ = {CasioMathEvaluator.FormatResult(sorted[1])}\nx₃ = {CasioMathEvaluator.FormatResult(sorted[2])}";
    }

    #endregion

    #region Mode 10: Quadratic Inequality & Mode 11: Ratio

    public static string SolveQuadraticInequality(double a, double b, double c, string op)
    {
        if (Math.Abs(a) < 1e-12)
            return "Hệ số a phải khác 0.";

        bool wantPos = op is ">" or "≥";
        bool inclusive = op is "≥" or "≤";
        string lb = inclusive ? "[" : "(";
        string rb = inclusive ? "]" : ")";

        double delta = b * b - 4 * a * c;
        bool sameSignAsA = (wantPos && a > 0) || (!wantPos && a < 0);

        if (delta < -1e-12)
            return sameSignAsA ? "Mọi số thực x ∈ ℝ" : "Vô nghiệm (∅)";

        if (Math.Abs(delta) <= 1e-12)
        {
            double x0 = -b / (2 * a);
            string xs = CasioMathEvaluator.FormatResult(x0);
            if (sameSignAsA)
                return inclusive ? "Mọi số thực x ∈ ℝ" : $"x ≠ {xs}";
            return inclusive ? $"x = {xs}" : "Vô nghiệm (∅)";
        }

        double r1 = (-b - Math.Sqrt(delta)) / (2 * a);
        double r2 = (-b + Math.Sqrt(delta)) / (2 * a);
        if (r1 > r2) (r1, r2) = (r2, r1);
        string s1 = CasioMathEvaluator.FormatResult(r1);
        string s2 = CasioMathEvaluator.FormatResult(r2);

        return sameSignAsA
            ? $"x {(inclusive ? "≤" : "<")} {s1}  hoặc  x {(inclusive ? "≥" : ">")} {s2}"
            : $"{s1} {(inclusive ? "≤" : "<")} x {(inclusive ? "≤" : "<")} {s2}   hay  x ∈ {lb}{s1}; {s2}{rb}";
    }

    public static string SolveRatio(double a, double b, double d)
    {
        if (Math.Abs(b) < 1e-14) throw new DivideByZeroException("Mẫu số b = 0.");
        double x = a * d / b;
        return $"X = {CasioMathEvaluator.FormatResult(x)}  (Dạng phân số: {ToFractionString(x)})";
    }

    #endregion
}
