using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

namespace BHT.AI.Recognition;

public sealed record PhysicsConstantDef(int Code, string Symbol, string Name, double Value, string Unit);
public sealed record UnitConversionDef(int Code, string Label, string FromUnit, string ToUnit, Func<double, double> Convert);

public static class CasioClassWizExtended
{
    public static IReadOnlyList<PhysicsConstantDef> PhysicsConstants { get; } = new[]
    {
        new PhysicsConstantDef(1,  "c₀",  "Tốc độ ánh sáng chân không",   2.99792458e8,   "m/s"),
        new PhysicsConstantDef(2,  "h",   "Hằng số Planck",               6.62607015e-34, "J·s"),
        new PhysicsConstantDef(3,  "ħ",   "Hằng số Planck rút gọn",       1.054571817e-34,"J·s"),
        new PhysicsConstantDef(4,  "G",   "Hằng số hấp dẫn Newton",       6.67430e-11,    "m³/(kg·s²)"),
        new PhysicsConstantDef(5,  "g",   "Gia tốc trọng trường chuẩn",   9.80665,        "m/s²"),
        new PhysicsConstantDef(6,  "e",   "Điện tích nguyên tố",          1.602176634e-19,"C"),
        new PhysicsConstantDef(7,  "mₑ",  "Khối lượng electron",          9.1093837015e-31,"kg"),
        new PhysicsConstantDef(8,  "mₚ",  "Khối lượng proton",            1.67262192369e-27,"kg"),
        new PhysicsConstantDef(9,  "mₙ",  "Khối lượng neutron",           1.67492749804e-27,"kg"),
        new PhysicsConstantDef(10, "u",   "Đơn vị khối lượng nguyên tử",  1.6605390666e-27,"kg"),
        new PhysicsConstantDef(11, "Nₐ",  "Hằng số Avogadro",             6.02214076e23,  "mol⁻¹"),
        new PhysicsConstantDef(12, "kB",  "Hằng số Boltzmann",            1.380649e-23,   "J/K"),
        new PhysicsConstantDef(13, "R",   "Hằng số khí lý tưởng",         8.314462618,    "J/(mol·K)"),
        new PhysicsConstantDef(14, "Vₘ",  "Thể tích mol khí lý tưởng",    0.02271095464,  "m³/mol"),
        new PhysicsConstantDef(15, "F",   "Hằng số Faraday",              96485.33212,    "C/mol"),
        new PhysicsConstantDef(16, "ε₀",  "Hằng số điện môi chân không",  8.8541878128e-12,"F/m"),
        new PhysicsConstantDef(17, "μ₀",  "Độ từ thẩm chân không",        1.25663706212e-6,"N/A²"),
        new PhysicsConstantDef(18, "σ",   "Hằng số Stefan-Boltzmann",     5.670374419e-8, "W/(m²·K⁴)"),
        new PhysicsConstantDef(19, "kₑ",  "Hằng số Coulomb (1/4πε₀)",     8.9875517923e9, "N·m²/C²"),
        new PhysicsConstantDef(20, "atm", "Áp suất khí quyển chuẩn",      101325.0,       "Pa")
    };

    public static IReadOnlyList<UnitConversionDef> UnitConversions { get; } = new[]
    {
        new UnitConversionDef(1,  "01: in → cm",     "in",   "cm",  v => v * 2.54),
        new UnitConversionDef(2,  "02: cm → in",     "cm",   "in",  v => v / 2.54),
        new UnitConversionDef(3,  "03: ft → m",      "ft",   "m",   v => v * 0.3048),
        new UnitConversionDef(4,  "04: m → ft",      "m",    "ft",  v => v / 0.3048),
        new UnitConversionDef(5,  "05: mile → km",   "mile", "km",  v => v * 1.609344),
        new UnitConversionDef(6,  "06: km → mile",   "km",   "mile",v => v / 1.609344),
        new UnitConversionDef(7,  "07: lb → kg",     "lb",   "kg",  v => v * 0.45359237),
        new UnitConversionDef(8,  "08: kg → lb",     "kg",   "lb",  v => v / 0.45359237),
        new UnitConversionDef(9,  "09: °F → °C",     "°F",   "°C",  v => (v - 32.0) * 5.0 / 9.0),
        new UnitConversionDef(10, "10: °C → °F",     "°C",   "°F",  v => v * 9.0 / 5.0 + 32.0),
        new UnitConversionDef(11, "11: km/h → m/s",  "km/h", "m/s", v => v / 3.6),
        new UnitConversionDef(12, "12: m/s → km/h",  "m/s",  "km/h",v => v * 3.6),
        new UnitConversionDef(13, "13: atm → Pa",    "atm",  "Pa",  v => v * 101325.0),
        new UnitConversionDef(14, "14: cal → J",     "cal",  "J",   v => v * 4.184),
        new UnitConversionDef(15, "15: J → cal",     "J",    "cal", v => v / 4.184),
        new UnitConversionDef(16, "16: hp → kW",     "hp",   "kW",  v => v * 0.745699872),
        new UnitConversionDef(17, "17: eV → J",      "eV",   "J",   v => v * 1.602176634e-19),
        new UnitConversionDef(18, "18: deg → rad",   "deg",  "rad", v => v * Math.PI / 180.0)
    };

    public static (double R, double Theta, string Report) ComputePol(double x, double y, bool isDegreeMode)
    {
        double r = Math.Sqrt(x * x + y * y);
        double rad = Math.Atan2(y, x);
        double theta = isDegreeMode ? rad * 180.0 / Math.PI : rad;
        string unit = isDegreeMode ? "°" : " rad";
        string report = $"r = {CasioMathEvaluator.FormatResult(r)} ,  θ = {CasioMathEvaluator.FormatResult(theta)}{unit}";
        return (r, theta, report);
    }

    public static (double X, double Y, string Report) ComputeRec(double r, double theta, bool isDegreeMode)
    {
        double rad = isDegreeMode ? theta * Math.PI / 180.0 : theta;
        double x = r * Math.Cos(rad);
        double y = r * Math.Sin(rad);
        if (Math.Abs(x) < 1e-12) x = 0;
        if (Math.Abs(y) < 1e-12) y = 0;
        string report = $"X = {CasioMathEvaluator.FormatResult(x)} ,  Y = {CasioMathEvaluator.FormatResult(y)}";
        return (x, y, report);
    }

    public static string ToMixedFractionString(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return "Math ERROR";
        string improper = CasioClassWizEngine.ToFractionString(value);
        if (!improper.Contains('/')) return improper;
        var parts = improper.Split('/');
        if (!long.TryParse(parts[0], out long num) || !long.TryParse(parts[1], out long den) || den <= 1)
            return improper;

        long whole = num / den;
        long rem = Math.Abs(num % den);
        if (whole == 0 || rem == 0) return improper;
        return $"{whole} {rem}/{den}  (= {improper})";
    }

    public static string ToEngineeringString(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return "Math ERROR";
        if (value == 0) return "0 × 10⁰";
        double exp3 = Math.Floor(Math.Log10(Math.Abs(value)) / 3.0) * 3.0;
        double mantissa = value / Math.Pow(10.0, exp3);
        return $"{mantissa.ToString("0.######", CultureInfo.InvariantCulture)} × 10^({(int)exp3})";
    }

    public static string ComputeBaseNOperation(string exprA, int baseA, string exprB, int baseB, string op)
    {
        uint a = unchecked((uint)Convert.ToInt32(exprA.Trim(), baseA));
        uint b = op == "NOT" ? 0u : unchecked((uint)Convert.ToInt32(exprB.Trim(), baseB));
        uint res = op switch
        {
            "+" => unchecked(a + b),
            "-" => unchecked(a - b),
            "×" or "*" => unchecked(a * b),
            "÷" or "/" => b == 0 ? throw new DivideByZeroException("Math ERROR") : a / b,
            "AND" => a & b,
            "OR" => a | b,
            "XOR" => a ^ b,
            "XNOR" => ~(a ^ b),
            "NOT" => ~a,
            _ => throw new InvalidOperationException($"Phép toán không hỗ trợ: {op}")
        };
        int signed = unchecked((int)res);
        string binStr = Convert.ToString(signed, 2);
        if (binStr.Length > 16 && signed >= 0) binStr = Convert.ToString(signed, 2);
        return $"DEC: {signed}\nHEX: {signed:X}\nOCT: {Convert.ToString(signed, 8)}\nBIN: {binStr}";
    }

    public static string ComputeStatistics2VarRegression(IReadOnlyList<double> xs, IReadOnlyList<double> ys, string model = "Linear")
    {
        if (xs.Count != ys.Count || xs.Count < 2)
            throw new InvalidOperationException("Cần ít nhất 2 cặp điểm (x, y) có cùng số lượng phần tử.");

        int n = xs.Count;
        double sumX = xs.Sum(), sumY = ys.Sum();
        double meanX = sumX / n, meanY = sumY / n;
        double sumX2 = xs.Sum(x => x * x), sumY2 = ys.Sum(y => y * y);
        double sumXY = 0;
        for (int i = 0; i < n; i++) sumXY += xs[i] * ys[i];

        double ssXX = sumX2 - n * meanX * meanX;
        double ssYY = sumY2 - n * meanY * meanY;
        double ssXY = sumXY - n * meanX * meanY;

        double sigmaX = Math.Sqrt(Math.Max(0, ssXX / n));
        double sX = Math.Sqrt(Math.Max(0, ssXX / (n - 1)));
        double sigmaY = Math.Sqrt(Math.Max(0, ssYY / n));
        double sY = Math.Sqrt(Math.Max(0, ssYY / (n - 1)));
        double r = (ssXX > 0 && ssYY > 0) ? ssXY / Math.Sqrt(ssXX * ssYY) : 0;

        var sb = new StringBuilder();
        sb.AppendLine($"n = {n}   x̄ = {meanX:0.####}   ȳ = {meanY:0.####}");
        sb.AppendLine($"Σx = {sumX:0.####}   Σy = {sumY:0.####}   Σxy = {sumXY:0.####}");
        sb.AppendLine($"σx = {sigmaX:0.####}   sx = {sX:0.####}   σy = {sigmaY:0.####}   sy = {sY:0.####}");

        switch (model)
        {
            case "Quadratic":
            {
                if (n < 3) throw new InvalidOperationException("Hồi quy bậc 2 cần ít nhất 3 cặp (x, y).");
                double sx3 = xs.Sum(x => x * x * x), sx4 = xs.Sum(x => x * x * x * x);
                double sx2y = 0;
                for (int i = 0; i < n; i++) sx2y += xs[i] * xs[i] * ys[i];
                double[,] m =
                {
                    { n,    sumX,  sumX2 },
                    { sumX, sumX2, sx3 },
                    { sumX2,sx3,   sx4 }
                };
                double[] sol = CasioClassWizEngine.SolveLinearSystem(m, new[] { sumY, sumXY, sx2y });
                sb.AppendLine($"y = a + bx + cx²");
                sb.AppendLine($"a = {sol[0]:0.#####}   b = {sol[1]:0.#####}   c = {sol[2]:0.#####}");
                break;
            }
            case "Exp":
            {
                if (ys.Any(y => y <= 0)) throw new InvalidOperationException("Hồi quy mũ y = a·e^(bx) yêu cầu y > 0.");
                var lnY = ys.Select(v => Math.Log(v)).ToList();
                (double aLn, double b, double rr) = FitLinear(xs, lnY);
                double a = Math.Exp(aLn);
                sb.AppendLine($"y = a·e^(bx)  ⇒  a = {a:0.#####},  b = {b:0.#####},  r = {rr:0.#####}");
                break;
            }
            case "Log":
            {
                if (xs.Any(x => x <= 0)) throw new InvalidOperationException("Hồi quy log y = a + b·ln(x) yêu cầu x > 0.");
                var lnX = xs.Select(v => Math.Log(v)).ToList();
                (double a, double b, double rr) = FitLinear(lnX, ys);
                sb.AppendLine($"y = a + b·ln(x)  ⇒  a = {a:0.#####},  b = {b:0.#####},  r = {rr:0.#####}");
                break;
            }
            case "Power":
            {
                if (xs.Any(x => x <= 0) || ys.Any(y => y <= 0))
                    throw new InvalidOperationException("Hồi quy lũy thừa y = a·x^b yêu cầu x > 0 và y > 0.");
                var lnX = xs.Select(v => Math.Log(v)).ToList();
                var lnY = ys.Select(v => Math.Log(v)).ToList();
                (double aLn, double b, double rr) = FitLinear(lnX, lnY);
                sb.AppendLine($"y = a·x^b  ⇒  a = {Math.Exp(aLn):0.#####},  b = {b:0.#####},  r = {rr:0.#####}");
                break;
            }
            default:
            {
                double b = Math.Abs(ssXX) > 1e-12 ? ssXY / ssXX : 0;
                double a = meanY - b * meanX;
                sb.AppendLine($"y = a + bx  ⇒  a = {a:0.#####},  b = {b:0.#####}");
                sb.AppendLine($"Hệ số tương quan r = {r:0.######},  r² = {r * r:0.######}");
                break;
            }
        }
        return sb.ToString().TrimEnd();
    }

    private static (double A, double B, double R) FitLinear(IReadOnlyList<double> xs, IReadOnlyList<double> ys)
    {
        int n = xs.Count;
        double mx = xs.Average(), my = ys.Average();
        double sxx = 0, syy = 0, sxy = 0;
        for (int i = 0; i < n; i++)
        {
            double dx = xs[i] - mx, dy = ys[i] - my;
            sxx += dx * dx;
            syy += dy * dy;
            sxy += dx * dy;
        }
        double b = Math.Abs(sxx) > 1e-12 ? sxy / sxx : 0;
        double a = my - b * mx;
        double r = (sxx > 0 && syy > 0) ? sxy / Math.Sqrt(sxx * syy) : 0;
        return (a, b, r);
    }

    public static double InverseNormalCdf(double area, double mean, double sigma)
    {
        if (area <= 0 || area >= 1 || sigma <= 0)
            throw new ArithmeticException("Yêu cầu 0 < Area < 1 và σ > 0.");

        // Acklam's rational approximation for standard normal quantile
        const double a1 = -3.969683028665376e+01, a2 = 2.209460984245205e+02, a3 = -2.759285104469687e+02;
        const double a4 = 1.383577518672690e+02, a5 = -3.066479806614716e+01, a6 = 2.506628277459239e+00;
        const double b1 = -5.447609879822406e+01, b2 = 1.615858368580409e+02, b3 = -1.556989798598866e+02;
        const double b4 = 6.680131188771972e+01, b5 = -1.328068155288572e+01;
        const double c1 = -7.784894002430293e-03, c2 = -3.223964580411365e-01, c3 = -2.400758277161838e+00;
        const double c4 = -2.549732539343734e+00, c5 = 4.374664141464968e+00, c6 = 2.938163982698783e+00;
        const double d1 = 7.784695709041462e-03, d2 = 3.224671290700398e-01, d3 = 2.445134137142996e+00, d4 = 3.754408661907416e+00;

        const double pLow = 0.02425, pHigh = 1 - pLow;
        double z;
        if (area < pLow)
        {
            double q = Math.Sqrt(-2 * Math.Log(area));
            z = (((((c1 * q + c2) * q + c3) * q + c4) * q + c5) * q + c6) /
                ((((d1 * q + d2) * q + d3) * q + d4) * q + 1);
        }
        else if (area <= pHigh)
        {
            double q = area - 0.5, r = q * q;
            z = (((((a1 * r + a2) * r + a3) * r + a4) * r + a5) * r + a6) * q /
                (((((b1 * r + b2) * r + b3) * r + b4) * r + b5) * r + 1);
        }
        else
        {
            double q = Math.Sqrt(-2 * Math.Log(1 - area));
            z = -(((((c1 * q + c2) * q + c3) * q + c4) * q + c5) * q + c6) /
                 ((((d1 * q + d2) * q + d3) * q + d4) * q + 1);
        }
        return mean + sigma * z;
    }

    public static double BinomialCdf(int k, int n, double p)
    {
        if (n < 0 || p < 0 || p > 1) throw new ArithmeticException("Tham số Binomial không hợp lệ.");
        if (k < 0) return 0;
        if (k >= n) return 1;
        double sum = 0;
        for (int i = 0; i <= k; i++)
            sum += CasioClassWizEngine.BinomialPm(i, n, p);
        return Math.Clamp(sum, 0, 1);
    }

    public static double PoissonCdf(int k, double lambda)
    {
        if (lambda <= 0) throw new ArithmeticException("λ phải > 0.");
        if (k < 0) return 0;
        double sum = 0;
        for (int i = 0; i <= k; i++)
            sum += CasioClassWizEngine.PoissonPm(i, lambda);
        return Math.Clamp(sum, 0, 1);
    }

    public static string SolveQuartic(double a, double b, double c, double d, double e)
    {
        if (Math.Abs(a) < 1e-12)
            return CasioClassWizEngine.SolveCubic(b, c, d, e);

        // Depress & run Durand-Kerner complex root finder for all 4 roots (handles real + complex roots accurately)
        double b1 = b / a, c1 = c / a, d1 = d / a, e1 = e / a;
        Complex[] roots =
        {
            new(1.0, 0.0),
            new(0.4, 0.9),
            new(-0.6, 0.5),
            new(-0.3, -0.8)
        };
        double scale = Math.Max(1.0, Math.Pow(Math.Max(1.0, Math.Abs(e1)), 0.25));
        for (int i = 0; i < 4; i++) roots[i] *= scale;

        Complex EvalPoly(Complex z) => (((z + b1) * z + c1) * z + d1) * z + e1;

        for (int iter = 0; iter < 120; iter++)
        {
            double maxStep = 0;
            for (int i = 0; i < 4; i++)
            {
                Complex denom = Complex.One;
                for (int j = 0; j < 4; j++)
                {
                    if (i != j) denom *= (roots[i] - roots[j]);
                }
                if (denom.Magnitude < 1e-15) continue;
                Complex delta = EvalPoly(roots[i]) / denom;
                roots[i] -= delta;
                maxStep = Math.Max(maxStep, delta.Magnitude);
            }
            if (maxStep < 1e-11) break;
        }

        // Order real roots descending first, then complex pairs
        var ordered = roots
            .Select(z => Math.Abs(z.Imaginary) < 1e-6 ? new Complex(Math.Abs(z.Real) < 1e-10 ? 0 : z.Real, 0) : z)
            .OrderByDescending(z => Math.Abs(z.Imaginary) < 1e-6 ? 1 : 0)
            .ThenByDescending(z => z.Real)
            .ThenByDescending(z => z.Imaginary)
            .ToList();

        var sb = new StringBuilder();
        for (int i = 0; i < ordered.Count; i++)
        {
            var r = ordered[i];
            string formatted = Math.Abs(r.Imaginary) < 1e-6
                ? CasioMathEvaluator.FormatResult(r.Real)
                : FormatComplex(r);
            sb.AppendLine($"x{Subscript(i + 1)} = {formatted}");
        }
        return sb.ToString().TrimEnd();
    }

    public static string SolveCubicInequality(double a, double b, double c, double d, string op)
    {
        if (Math.Abs(a) < 1e-12)
            return CasioClassWizEngine.SolveQuadraticInequality(b, c, d, op);

        var roots = FindCubicRealRoots(a, b, c, d);
        roots.Sort();

        // Sample test points on each open interval separated by real roots
        var testPts = new List<double>();
        if (roots.Count == 0)
        {
            testPts.Add(0);
        }
        else
        {
            testPts.Add(roots[0] - 1.0);
            for (int i = 0; i < roots.Count - 1; i++)
                testPts.Add(0.5 * (roots[i] + roots[i + 1]));
            testPts.Add(roots[^1] + 1.0);
        }

        double F(double x) => ((a * x + b) * x + c) * x + d;
        bool MatchSign(double v) => op switch
        {
            ">" => v > 0,
            ">=" or "≥" => v > 0,
            "<" => v < 0,
            "<=" or "≤" => v < 0,
            _ => false
        };
        bool inclusive = op is ">=" or "≥" or "<=" or "≤";
        string le = inclusive ? " ≤ " : " < ";
        string ge = inclusive ? " ≥ " : " > ";

        var intervals = new List<string>();
        for (int i = 0; i < testPts.Count; i++)
        {
            if (!MatchSign(F(testPts[i]))) continue;
            if (roots.Count == 0)
            {
                intervals.Add("∀ x ∈ ℝ");
                break;
            }
            if (i == 0) intervals.Add($"x{(inclusive ? " ≤ " : " < ")}{CasioMathEvaluator.FormatResult(roots[0])}");
            else if (i == testPts.Count - 1) intervals.Add($"x{ge}{CasioMathEvaluator.FormatResult(roots[^1])}");
            else intervals.Add($"{CasioMathEvaluator.FormatResult(roots[i - 1])}{le}x{le}{CasioMathEvaluator.FormatResult(roots[i])}");
        }

        return intervals.Count == 0
            ? (inclusive && roots.Count > 0 ? $"x ∈ {{ {string.Join(", ", roots.Select(CasioMathEvaluator.FormatResult))} }}" : "Vô nghiệm (∅)")
            : string.Join("  hoặc  ", intervals);
    }

    private static List<double> FindCubicRealRoots(double a, double b, double c, double d)
    {
        double p = (3 * a * c - b * b) / (3 * a * a);
        double q = (2 * b * b * b - 9 * a * b * c + 27 * a * a * d) / (27 * a * a * a);
        double disc = (q * q) / 4.0 + (p * p * p) / 27.0;
        double shift = -b / (3.0 * a);

        var list = new List<double>();
        if (disc > 1e-12)
        {
            double s = Math.Sqrt(disc);
            double r1 = Math.Cbrt(-q / 2.0 + s) + Math.Cbrt(-q / 2.0 - s) + shift;
            list.Add(r1);
        }
        else if (Math.Abs(disc) <= 1e-12)
        {
            if (Math.Abs(p) < 1e-12 && Math.Abs(q) < 1e-12)
                list.Add(shift);
            else
            {
                double u = Math.Cbrt(-q / 2.0);
                list.Add(2 * u + shift);
                list.Add(-u + shift);
            }
        }
        else
        {
            double rad = Math.Sqrt(-p / 3.0);
            double theta = Math.Acos(Math.Clamp(-q / (2 * rad * rad * rad), -1.0, 1.0));
            list.Add(2 * rad * Math.Cos(theta / 3.0) + shift);
            list.Add(2 * rad * Math.Cos((theta + 2 * Math.PI) / 3.0) + shift);
            list.Add(2 * rad * Math.Cos((theta + 4 * Math.PI) / 3.0) + shift);
        }

        // Deduplicate near-identical roots
        var distinct = new List<double>();
        foreach (double r in list.OrderBy(v => v))
        {
            if (distinct.Count == 0 || Math.Abs(distinct[^1] - r) > 1e-6)
                distinct.Add(Math.Abs(r) < 1e-10 ? 0 : r);
        }
        return distinct;
    }

    public static (bool IsTrue, double LeftVal, double RightVal, string Report) EvaluateVerify(
        string leftExpr, string op, string rightExpr, bool isDegree, double ans, IReadOnlyDictionary<string, double>? vars = null)
    {
        double l = CasioMathEvaluator.Evaluate(leftExpr, isDegree, ans, vars);
        double r = CasioMathEvaluator.Evaluate(rightExpr, isDegree, ans, vars);
        const double eps = 1e-9;
        bool ok = op switch
        {
            "=" => Math.Abs(l - r) <= eps * Math.Max(1.0, Math.Max(Math.Abs(l), Math.Abs(r))),
            "≠" or "!=" => Math.Abs(l - r) > eps * Math.Max(1.0, Math.Max(Math.Abs(l), Math.Abs(r))),
            "<" => l < r - eps,
            ">" => l > r + eps,
            "≤" or "<=" => l <= r + eps,
            "≥" or ">=" => l >= r - eps,
            _ => throw new FormatException($"Toán tử Verify không hợp lệ: {op}")
        };
        string verdict = ok ? "TRUE (Đúng)" : "FALSE (Sai)";
        string report = $"{verdict}   [{CasioMathEvaluator.FormatResult(l)} {op} {CasioMathEvaluator.FormatResult(r)}]";
        return (ok, l, r, report);
    }

    public static Dictionary<string, double> EvaluateSpreadsheet(IReadOnlyDictionary<string, string> rawCells, bool isDegree)
    {
        var values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        // Up to 6 relaxation passes handle forward references A1->B1->C1 cleanly
        for (int pass = 0; pass < 6; pass++)
        {
            foreach (var kv in rawCells)
            {
                string key = kv.Key.ToUpperInvariant();
                string raw = kv.Value?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(raw))
                {
                    values[key] = 0;
                    continue;
                }

                string expr = raw.StartsWith('=') ? raw[1..].Trim() : raw;
                // Expand range aggregates SUM(A1:A5), MEAN(A1:A5), MIN(A1:A5), MAX(A1:A5)
                expr = Regex.Replace(expr, @"\b(SUM|MEAN|MIN|MAX)\s*\(\s*([A-D][1-5])\s*:\s*([A-D][1-5])\s*\)", m =>
                {
                    string agg = m.Groups[1].Value.ToUpperInvariant();
                    var cells = ExpandCellRange(m.Groups[2].Value, m.Groups[3].Value)
                        .Select(c => values.TryGetValue(c, out double v) ? v : 0.0)
                        .ToList();
                    if (cells.Count == 0) return "0";
                    double res = agg switch
                    {
                        "SUM" => cells.Sum(),
                        "MEAN" => cells.Average(),
                        "MIN" => cells.Min(),
                        "MAX" => cells.Max(),
                        _ => 0
                    };
                    return $"({res.ToString("R", CultureInfo.InvariantCulture)})";
                }, RegexOptions.IgnoreCase);

                // Replace individual cell references like A1, B3
                expr = Regex.Replace(expr, @"\b([A-D][1-5])\b", m =>
                {
                    string ck = m.Groups[1].Value.ToUpperInvariant();
                    return values.TryGetValue(ck, out double v)
                        ? $"({v.ToString("R", CultureInfo.InvariantCulture)})"
                        : "0";
                }, RegexOptions.IgnoreCase);

                try
                {
                    values[key] = CasioMathEvaluator.Evaluate(expr, isDegree, 0);
                }
                catch
                {
                    values[key] = double.NaN;
                }
            }
        }
        return values;
    }

    private static IEnumerable<string> ExpandCellRange(string start, string end)
    {
        char c1 = char.ToUpperInvariant(start[0]), c2 = char.ToUpperInvariant(end[0]);
        int r1 = start[1] - '0', r2 = end[1] - '0';
        int colMin = Math.Min(c1, c2), colMax = Math.Max(c1, c2);
        int rowMin = Math.Min(r1, r2), rowMax = Math.Max(r1, r2);
        for (int r = rowMin; r <= rowMax; r++)
            for (int c = colMin; c <= colMax; c++)
                yield return $"{(char)c}{r}";
    }

    private static string FormatComplex(Complex c)
    {
        string sign = c.Imaginary >= 0 ? "+" : "-";
        return $"{CasioMathEvaluator.FormatResult(c.Real)} {sign} {CasioMathEvaluator.FormatResult(Math.Abs(c.Imaginary))}i";
    }

    private static string Subscript(int n) => n switch
    {
        1 => "₁",
        2 => "₂",
        3 => "₃",
        4 => "₄",
        _ => n.ToString(CultureInfo.InvariantCulture)
    };
}
