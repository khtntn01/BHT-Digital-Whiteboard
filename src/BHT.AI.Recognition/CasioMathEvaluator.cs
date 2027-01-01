using System;
using System.Collections.Generic;
using System.Globalization;

namespace BHT.AI.Recognition;

/// <summary>
/// Evaluates scientific calculator expressions for the Casio fx-580VN X / fx-880BTG pocket calculator.
/// Supports DEG/RAD, Ans, trig (sin/cos/tan/asin/acos/atan), log/ln, sqrt/cbrt, powers (^), factorial (!), π, and e.
/// </summary>
public static class CasioMathEvaluator
{
    public static double Evaluate(string expression, bool isDegreeMode, double ansValue, IReadOnlyDictionary<string, double>? variables = null)
    {
        if (string.IsNullOrWhiteSpace(expression))
            throw new FormatException("Biểu thức trống.");

        string pre = expression
            .Replace("×", "*")
            .Replace("÷", "/")
            .Replace("−", "-")
            .Replace("√", "sqrt")
            .Replace("∛", "cbrt")
            .Replace("π", "pi")
            .Replace("Ran#", Random.Shared.NextDouble().ToString("0.######", CultureInfo.InvariantCulture))
            .Replace("PreAns", $"({ansValue.ToString("R", CultureInfo.InvariantCulture)})")
            .Replace("Ans", $"({ansValue.ToString("R", CultureInfo.InvariantCulture)})")
            .Replace("ans", $"({ansValue.ToString("R", CultureInfo.InvariantCulture)})");

        // Convert Casio DMS literals like 1°30'0" or 1°30' before function parsing
        pre = PreprocessDmsLiterals(pre, isDegreeMode);

        // Evaluate 2-arg and 3-arg Casio ClassWiz helpers before variable substitution so X inside int/diff/sum works
        pre = PreprocessCasioFunctions(pre, isDegreeMode, ansValue, variables);

        if (variables != null && variables.Count > 0)
        {
            // Keep lowercase 'e' strictly as Euler's constant (fx-580VN X uses uppercase E for variable E)
            pre = System.Text.RegularExpressions.Regex.Replace(pre, @"\b([A-FMXYa-df-mxy])\b", m =>
            {
                string key = m.Groups[1].Value.ToUpperInvariant();
                if (variables.TryGetValue(key, out double val))
                    return $"({val.ToString("R", CultureInfo.InvariantCulture)})";
                return m.Value;
            });
        }

        string normalized = pre.Replace(",", ".");

        var tokens = Tokenize(normalized);
        if (tokens.Count == 0)
            throw new FormatException("Biểu thức không hợp lệ.");

        int pos = 0;
        double result = ParseAddSub(tokens, ref pos, isDegreeMode);
        if (pos < tokens.Count)
            throw new FormatException($"Ký tự thừa: {tokens[pos]}");

        if (double.IsNaN(result) || double.IsInfinity(result))
            throw new ArithmeticException("Math ERROR");

        // Clean tiny floating-point noise near 0 (e.g. sin(pi), cos(90 deg))
        if (Math.Abs(result) < 1e-12)
            result = 0.0;
        return result;
    }

    private static string PreprocessDmsLiterals(string s, bool isDegreeMode)
    {
        // Match full 1°30'15.5" or 1°30' or standalone 30°
        s = System.Text.RegularExpressions.Regex.Replace(s,
            @"(-?\d+(?:\.\d+)?)°(\d+(?:\.\d+)?)'(?:(\d+(?:\.\d+)?)""?)?",
            m =>
            {
                double d = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                double min = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                double sec = m.Groups[3].Success ? double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
                double sign = d < 0 ? -1.0 : 1.0;
                double val = sign * (Math.Abs(d) + min / 60.0 + sec / 3600.0);
                if (!isDegreeMode) val *= Math.PI / 180.0;
                return $"({val.ToString("R", CultureInfo.InvariantCulture)})";
            });

        s = System.Text.RegularExpressions.Regex.Replace(s,
            @"(-?\d+(?:\.\d+)?)°",
            m =>
            {
                double d = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                if (!isDegreeMode) d *= Math.PI / 180.0;
                return $"({d.ToString("R", CultureInfo.InvariantCulture)})";
            });
        return s;
    }

    private static string PreprocessCasioFunctions(string s, bool isDegree, double ans, IReadOnlyDictionary<string, double>? vars)
    {
        string[] fnNames = { "gcd", "lcm", "npr", "ncr", "logb", "root", "ranint", "pol", "rec", "int", "diff", "sum" };
        for (int pass = 0; pass < 10; pass++)
        {
            bool replacedAny = false;
            int idx = 0;
            while (idx < s.Length)
            {
                string? matchedFn = null;
                int openParenIdx = -1;

                foreach (var fn in fnNames)
                {
                    if (idx + fn.Length < s.Length &&
                        string.Compare(s, idx, fn, 0, fn.Length, StringComparison.OrdinalIgnoreCase) == 0 &&
                        (idx == 0 || !char.IsLetterOrDigit(s[idx - 1])))
                    {
                        int j = idx + fn.Length;
                        while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
                        if (j < s.Length && s[j] == '(')
                        {
                            matchedFn = fn;
                            openParenIdx = j;
                            break;
                        }
                    }
                }

                if (matchedFn == null)
                {
                    idx++;
                    continue;
                }

                if (!TryExtractBalancedArgs(s, openParenIdx, out var args, out int closeIdx))
                {
                    idx = openParenIdx + 1;
                    continue;
                }

                // Wait until inner nested multi-arg helpers inside arguments don't block split, or evaluate directly
                string replacement = EvaluateCasioHelperCall(matchedFn, args, isDegree, ans, vars);
                s = string.Concat(s.AsSpan(0, idx), replacement, s.AsSpan(closeIdx + 1));
                replacedAny = true;
                idx += replacement.Length;
            }
            if (!replacedAny) break;
        }
        return s;
    }

    private static bool TryExtractBalancedArgs(string s, int openParenIdx, out List<string> args, out int closeIdx)
    {
        args = new List<string>();
        closeIdx = -1;
        int depth = 0;
        int argStart = openParenIdx + 1;
        for (int i = openParenIdx; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '(') depth++;
            else if (c == ')')
            {
                depth--;
                if (depth == 0)
                {
                    args.Add(s[argStart..i].Trim());
                    closeIdx = i;
                    return true;
                }
            }
            else if (depth == 1 && (c == ',' || c == ';'))
            {
                args.Add(s[argStart..i].Trim());
                argStart = i + 1;
            }
        }
        return false;
    }

    private static string EvaluateCasioHelperCall(string fn, List<string> args, bool isDegree, double ans, IReadOnlyDictionary<string, double>? vars)
    {
        double r = double.NaN;
        switch (fn)
        {
            case "gcd" when args.Count == 2:
                r = CasioClassWizEngine.Gcd((long)Math.Round(Evaluate(args[0], isDegree, ans, vars)), (long)Math.Round(Evaluate(args[1], isDegree, ans, vars)));
                break;
            case "lcm" when args.Count == 2:
                r = CasioClassWizEngine.Lcm((long)Math.Round(Evaluate(args[0], isDegree, ans, vars)), (long)Math.Round(Evaluate(args[1], isDegree, ans, vars)));
                break;
            case "npr" when args.Count == 2:
                r = CasioClassWizEngine.NPr((int)Math.Round(Evaluate(args[0], isDegree, ans, vars)), (int)Math.Round(Evaluate(args[1], isDegree, ans, vars)));
                break;
            case "ncr" when args.Count == 2:
                r = CasioClassWizEngine.NCr((int)Math.Round(Evaluate(args[0], isDegree, ans, vars)), (int)Math.Round(Evaluate(args[1], isDegree, ans, vars)));
                break;
            case "logb" when args.Count == 2:
            {
                double a = Evaluate(args[0], isDegree, ans, vars);
                double b = Evaluate(args[1], isDegree, ans, vars);
                if (a <= 0 || Math.Abs(a - 1) < 1e-12 || b <= 0) throw new ArithmeticException("Math ERROR");
                r = Math.Log(b) / Math.Log(a);
                break;
            }
            case "root" when args.Count == 2:
            {
                double n = Evaluate(args[0], isDegree, ans, vars);
                double x = Evaluate(args[1], isDegree, ans, vars);
                if (Math.Abs(n) < 1e-12) throw new ArithmeticException("Math ERROR");
                r = x < 0 && Math.Abs(Math.Round(n) - n) < 1e-9 && ((long)Math.Round(n) % 2 != 0)
                    ? -Math.Pow(-x, 1.0 / n)
                    : Math.Pow(x, 1.0 / n);
                break;
            }
            case "ranint" when args.Count == 2:
            {
                int a = (int)Math.Round(Evaluate(args[0], isDegree, ans, vars));
                int b = (int)Math.Round(Evaluate(args[1], isDegree, ans, vars));
                if (a > b) (a, b) = (b, a);
                r = Random.Shared.Next(a, b + 1);
                break;
            }
            case "pol" when args.Count == 2:
            {
                double x = Evaluate(args[0], isDegree, ans, vars);
                double y = Evaluate(args[1], isDegree, ans, vars);
                r = Math.Sqrt(x * x + y * y);
                break;
            }
            case "rec" when args.Count == 2:
            {
                double radVal = Evaluate(args[0], isDegree, ans, vars);
                double theta = Evaluate(args[1], isDegree, ans, vars);
                double rad = isDegree ? theta * Math.PI / 180.0 : theta;
                r = radVal * Math.Cos(rad);
                break;
            }
            case "int" when args.Count == 3:
            {
                double a = Evaluate(args[1], isDegree, ans, vars);
                double b = Evaluate(args[2], isDegree, ans, vars);
                r = DefiniteIntegralWithVars(args[0], a, b, isDegree, ans, vars);
                break;
            }
            case "diff" when args.Count == 2:
            {
                double x0 = Evaluate(args[1], isDegree, ans, vars);
                const double h = 1e-5;
                double fPlus = EvalWithX(args[0], x0 + h, isDegree, ans, vars);
                double fMinus = EvalWithX(args[0], x0 - h, isDegree, ans, vars);
                r = (fPlus - fMinus) / (2 * h);
                break;
            }
            case "sum" when args.Count == 3:
            {
                int a = (int)Math.Round(Evaluate(args[1], isDegree, ans, vars));
                int b = (int)Math.Round(Evaluate(args[2], isDegree, ans, vars));
                if (b < a || b - a > 100_000) throw new ArithmeticException("Math ERROR");
                double total = 0;
                for (int k = a; k <= b; k++)
                    total += EvalWithX(args[0], k, isDegree, ans, vars);
                r = total;
                break;
            }
            default:
                throw new FormatException($"Số lượng tham số hàm {fn}(...) không hợp lệ.");
        }

        return $"({r.ToString("R", CultureInfo.InvariantCulture)})";
    }

    private static double EvalWithX(string expr, double x, bool isDegree, double ans, IReadOnlyDictionary<string, double>? vars)
    {
        var d = vars != null ? new Dictionary<string, double>(vars, StringComparer.OrdinalIgnoreCase) : new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        d["X"] = x;
        return Evaluate(expr, isDegree, ans, d);
    }

    private static double DefiniteIntegralWithVars(string expr, double a, double b, bool isDegree, double ans, IReadOnlyDictionary<string, double>? vars)
    {
        const int n = 200;
        double h = (b - a) / n;
        double sum = EvalWithX(expr, a, isDegree, ans, vars) + EvalWithX(expr, b, isDegree, ans, vars);
        for (int i = 1; i < n; i++)
        {
            double w = (i % 2 == 0) ? 2.0 : 4.0;
            sum += w * EvalWithX(expr, a + i * h, isDegree, ans, vars);
        }
        return sum * h / 3.0;
    }

    public static string FormatResult(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            return "Math ERROR";
        if (Math.Abs(value) < 1e-12)
            return "0";
        if (Math.Abs(value) >= 1e10 || (Math.Abs(value) > 0 && Math.Abs(value) < 1e-7))
            return value.ToString("0.######E+0", CultureInfo.InvariantCulture);
        return value.ToString("0.##########", CultureInfo.InvariantCulture);
    }

    private enum TokenType { Number, Ident, Op, LParen, RParen }

    private readonly record struct Token(TokenType Type, string Text)
    {
        public override string ToString() => Text;
    }

    private static List<Token> Tokenize(string s)
    {
        var raw = new List<Token>();
        int i = 0;
        while (i < s.Length)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }

            if (char.IsDigit(c) || c == '.')
            {
                int start = i;
                bool hasExp = false;
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' ||
                       ((s[i] == 'e' || s[i] == 'E') && !hasExp && i + 1 < s.Length &&
                        (char.IsDigit(s[i + 1]) || s[i + 1] == '+' || s[i + 1] == '-'))))
                {
                    if (s[i] == 'e' || s[i] == 'E')
                    {
                        hasExp = true;
                        i++;
                        if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                        continue;
                    }
                    i++;
                }
                raw.Add(new Token(TokenType.Number, s.Substring(start, i - start)));
                continue;
            }

            if (char.IsLetter(c))
            {
                int start = i;
                while (i < s.Length && char.IsLetter(s[i])) i++;
                raw.Add(new Token(TokenType.Ident, s.Substring(start, i - start).ToLowerInvariant()));
                continue;
            }

            if (c == '(') { raw.Add(new Token(TokenType.LParen, "(")); i++; continue; }
            if (c == ')') { raw.Add(new Token(TokenType.RParen, ")")); i++; continue; }
            if (c is '+' or '-' or '*' or '/' or '^' or '!' or '%')
            {
                raw.Add(new Token(TokenType.Op, c.ToString()));
                i++;
                continue;
            }

            throw new FormatException($"Ký tự không hợp lệ: '{c}'");
        }

        // Insert implicit '*' for cases like 2pi, 2(3), (2)(3), 3sin(30), pi(2)
        var tokens = new List<Token>(raw.Count * 2);
        for (int k = 0; k < raw.Count; k++)
        {
            var cur = raw[k];
            if (k > 0)
            {
                var prev = raw[k - 1];
                bool prevEndsValue = prev.Type is TokenType.Number or TokenType.RParen
                    || (prev.Type == TokenType.Ident && prev.Text is "pi" or "e")
                    || (prev.Type == TokenType.Op && prev.Text is "!" or "%");
                bool curStartsFactor = cur.Type is TokenType.Number or TokenType.Ident or TokenType.LParen;
                if (prevEndsValue && curStartsFactor)
                    tokens.Add(new Token(TokenType.Op, "*"));
            }
            tokens.Add(cur);
        }

        return tokens;
    }

    private static double ParseAddSub(List<Token> tokens, ref int pos, bool isDegree)
    {
        double left = ParseMulDiv(tokens, ref pos, isDegree);
        while (pos < tokens.Count && tokens[pos].Type == TokenType.Op && (tokens[pos].Text == "+" || tokens[pos].Text == "-"))
        {
            string op = tokens[pos++].Text;
            double right = ParseMulDiv(tokens, ref pos, isDegree);
            left = op == "+" ? left + right : left - right;
        }
        return left;
    }

    private static double ParseMulDiv(List<Token> tokens, ref int pos, bool isDegree)
    {
        double left = ParseUnary(tokens, ref pos, isDegree);
        while (pos < tokens.Count && tokens[pos].Type == TokenType.Op && (tokens[pos].Text == "*" || tokens[pos].Text == "/"))
        {
            string op = tokens[pos++].Text;
            double right = ParseUnary(tokens, ref pos, isDegree);
            if (op == "/")
            {
                if (Math.Abs(right) < 1e-15) throw new DivideByZeroException("Math ERROR");
                left /= right;
            }
            else
            {
                left *= right;
            }
        }
        return left;
    }

    private static double ParseUnary(List<Token> tokens, ref int pos, bool isDegree)
    {
        if (pos < tokens.Count && tokens[pos].Type == TokenType.Op && (tokens[pos].Text == "+" || tokens[pos].Text == "-"))
        {
            string op = tokens[pos++].Text;
            double val = ParseUnary(tokens, ref pos, isDegree);
            return op == "-" ? -val : val;
        }
        return ParsePower(tokens, ref pos, isDegree);
    }

    private static double ParsePower(List<Token> tokens, ref int pos, bool isDegree)
    {
        double baseVal = ParsePostfix(tokens, ref pos, isDegree);
        if (pos < tokens.Count && tokens[pos].Type == TokenType.Op && tokens[pos].Text == "^")
        {
            pos++;
            double expVal = ParseUnary(tokens, ref pos, isDegree);
            return Math.Pow(baseVal, expVal);
        }
        return baseVal;
    }

    private static double ParsePostfix(List<Token> tokens, ref int pos, bool isDegree)
    {
        double val = ParsePrimary(tokens, ref pos, isDegree);
        while (pos < tokens.Count && tokens[pos].Type == TokenType.Op && (tokens[pos].Text == "!" || tokens[pos].Text == "%"))
        {
            string op = tokens[pos++].Text;
            if (op == "%")
            {
                val /= 100.0;
            }
            else
            {
                val = Factorial(val);
            }
        }
        return val;
    }

    private static double ParsePrimary(List<Token> tokens, ref int pos, bool isDegree)
    {
        if (pos >= tokens.Count)
            throw new FormatException("Thiếu toán hạng.");

        var tok = tokens[pos];
        if (tok.Type == TokenType.Number)
        {
            pos++;
            if (!double.TryParse(tok.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double num))
                throw new FormatException($"Số không hợp lệ: {tok.Text}");
            return num;
        }

        if (tok.Type == TokenType.LParen)
        {
            pos++;
            double val = ParseAddSub(tokens, ref pos, isDegree);
            if (pos >= tokens.Count || tokens[pos].Type != TokenType.RParen)
                throw new FormatException("Thiếu dấu ngoặc đóng ')'.");
            pos++;
            return val;
        }

        if (tok.Type == TokenType.Ident)
        {
            pos++;
            if (tok.Text == "pi") return Math.PI;
            if (tok.Text == "e") return Math.E;

            double arg;
            if (pos < tokens.Count && tokens[pos].Type == TokenType.LParen)
            {
                pos++;
                arg = ParseAddSub(tokens, ref pos, isDegree);
                if (pos >= tokens.Count || tokens[pos].Type != TokenType.RParen)
                    throw new FormatException("Thiếu dấu ngoặc đóng ')'.");
                pos++;
            }
            else
            {
                arg = ParseUnary(tokens, ref pos, isDegree);
            }

            double rad = isDegree ? arg * Math.PI / 180.0 : arg;
            return tok.Text switch
            {
                "sin" => Math.Sin(rad),
                "cos" => Math.Cos(rad),
                "tan" => Math.Abs(Math.Cos(rad)) < 1e-12 ? throw new ArithmeticException("Math ERROR") : Math.Tan(rad),
                "asin" => isDegree ? Math.Asin(arg) * 180.0 / Math.PI : Math.Asin(arg),
                "acos" => isDegree ? Math.Acos(arg) * 180.0 / Math.PI : Math.Acos(arg),
                "atan" => isDegree ? Math.Atan(arg) * 180.0 / Math.PI : Math.Atan(arg),
                "sinh" => Math.Sinh(arg),
                "cosh" => Math.Cosh(arg),
                "tanh" => Math.Tanh(arg),
                "asinh" => Math.Asinh(arg),
                "acosh" => arg < 1.0 ? throw new ArithmeticException("Math ERROR") : Math.Acosh(arg),
                "atanh" => Math.Abs(arg) >= 1.0 ? throw new ArithmeticException("Math ERROR") : Math.Atanh(arg),
                "sqrt" => arg < 0 ? throw new ArithmeticException("Math ERROR") : Math.Sqrt(arg),
                "cbrt" => Math.Cbrt(arg),
                "log" => arg <= 0 ? throw new ArithmeticException("Math ERROR") : Math.Log10(arg),
                "ln" => arg <= 0 ? throw new ArithmeticException("Math ERROR") : Math.Log(arg),
                "exp" => Math.Exp(arg),
                "abs" => Math.Abs(arg),
                "rnd" => Math.Round(arg, 10, MidpointRounding.AwayFromZero),
                "intg" => Math.Floor(arg),
                "intp" => Math.Truncate(arg),
                _ => throw new FormatException($"Hàm không hỗ trợ: {tok.Text}")
            };
        }

        throw new FormatException($"Cú pháp không hợp lệ tại '{tok.Text}'.");
    }

    private static double Factorial(double value)
    {
        if (value < 0 || Math.Abs(value - Math.Round(value)) > 1e-9 || value > 170)
            throw new ArithmeticException("Math ERROR");
        int n = (int)Math.Round(value);
        double acc = 1;
        for (int i = 2; i <= n; i++) acc *= i;
        return acc;
    }
}
