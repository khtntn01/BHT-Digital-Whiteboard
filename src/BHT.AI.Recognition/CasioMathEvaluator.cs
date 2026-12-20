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
    public static double Evaluate(string expression, bool isDegreeMode, double ansValue)
    {
        if (string.IsNullOrWhiteSpace(expression))
            throw new FormatException("Biểu thức trống.");

        string normalized = expression
            .Replace("×", "*")
            .Replace("÷", "/")
            .Replace("−", "-")
            .Replace("√", "sqrt")
            .Replace("π", "pi")
            .Replace("Ans", ansValue.ToString("R", CultureInfo.InvariantCulture))
            .Replace("ans", ansValue.ToString("R", CultureInfo.InvariantCulture))
            .Replace(",", ".");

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
                "sqrt" => arg < 0 ? throw new ArithmeticException("Math ERROR") : Math.Sqrt(arg),
                "cbrt" => Math.Cbrt(arg),
                "log" => arg <= 0 ? throw new ArithmeticException("Math ERROR") : Math.Log10(arg),
                "ln" => arg <= 0 ? throw new ArithmeticException("Math ERROR") : Math.Log(arg),
                "exp" => Math.Exp(arg),
                "abs" => Math.Abs(arg),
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
