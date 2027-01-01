using BHT.AI.Recognition;

namespace BHT.Tests;

public class CasioClassWizTests
{
    [Fact]
    public void ClassWiz_FractionDmsPrimeFactorAndCombinatorics_WorkAccurately()
    {
        Assert.Equal("3/4", CasioClassWizEngine.ToFractionString(0.75));
        Assert.Equal("-5/2", CasioClassWizEngine.ToFractionString(-2.5));
        Assert.Equal("1°30'0\"", CasioClassWizEngine.ToDmsString(1.5));
        Assert.Equal("2^2 × 3^2 × 5", CasioClassWizEngine.PrimeFactorize(180));
        Assert.Equal(6, CasioClassWizEngine.Gcd(12, 18));
        Assert.Equal(36, CasioClassWizEngine.Lcm(12, 18));
        Assert.Equal(20, CasioClassWizEngine.NPr(5, 2));
        Assert.Equal(10, CasioClassWizEngine.NCr(5, 2));

        var vars = new Dictionary<string, double> { ["A"] = 3, ["B"] = 4 };
        Assert.Equal(7, CasioMathEvaluator.Evaluate("A + B", true, 0, vars));
        Assert.Equal(6, CasioMathEvaluator.Evaluate("gcd(12,18)", true, 0));
        Assert.Equal(10, CasioMathEvaluator.Evaluate("ncr(5,2)", true, 0));
        Assert.Equal(3, CasioMathEvaluator.Evaluate("logb(2,8)", true, 0));
        Assert.Equal(3, CasioMathEvaluator.Evaluate("root(3,27)", true, 0));
    }

    [Fact]
    public void ClassWiz_CalculusAndSolve_ComputeExpectedValues()
    {
        // d/dx (x^2) at x=3 is 6
        Assert.Equal(6.0, CasioClassWizEngine.Derivative("x^2", 3, true), 4);
        // integral_0^3 x^2 dx = 9
        Assert.Equal(9.0, CasioClassWizEngine.DefiniteIntegral("x^2", 0, 3, true), 4);
        // sum_{k=1}^10 k = 55
        Assert.Equal(55.0, CasioClassWizEngine.Summation("x", 1, 10, true), 6);
        // solve x^2 - 9 = 0 near x=2 -> 3
        Assert.Equal(3.0, CasioClassWizEngine.SolveRoot("x^2 - 9 = 0", 2.0, true), 6);
    }

    [Fact]
    public void ClassWiz_ComplexBaseNMatrixVectorStatDist_WorkAccurately()
    {
        string cmplx = CasioClassWizEngine.ComputeComplexReport(3, 4, 1, -2, "+", true);
        Assert.Contains("4 + 2i", cmplx);
        Assert.Contains("|z₁| = 5", cmplx);

        string baseN = CasioClassWizEngine.ConvertBaseAll("255", 10);
        Assert.Contains("HEX: FF", baseN);
        Assert.Contains("BIN: 11111111", baseN);
        Assert.Contains("OCT: 377", baseN);

        double[,] a = { { 1, 2 }, { 3, 4 } };
        Assert.Equal(-2.0, CasioClassWizEngine.Determinant(a), 6);
        var inv = CasioClassWizEngine.InverseMatrix(a);
        var prod = CasioClassWizEngine.MultiplyMatrix(a, inv);
        Assert.Equal(1.0, prod[0, 0], 6);
        Assert.Equal(0.0, prod[0, 1], 6);

        string vec = CasioClassWizEngine.ComputeVectorReport(new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 }, true);
        Assert.Contains("a·b = 0", vec);
        Assert.Contains("a×b = (0; 0; 1)", vec);
        Assert.Contains("90°", vec);

        string stat = CasioClassWizEngine.ComputeStatistics1Var(new double[] { 2, 4, 6, 8 });
        Assert.Contains("x̄ = 5", stat);
        Assert.Contains("Med = 5", stat);

        Assert.Equal(0.5, CasioClassWizEngine.NormalCdf(0, 0, 1), 4);
        Assert.Equal(0.5, CasioClassWizEngine.BinomialPm(1, 2, 0.5), 6);
    }

    [Fact]
    public void ClassWiz_TableEquationsInequalityAndRatio_WorkAccurately()
    {
        string tbl = CasioClassWizEngine.BuildTable("x^2", "2x", 0, 2, 1, true);
        Assert.Contains("f(x)", tbl);
        Assert.Contains("g(x)", tbl);

        var sys = CasioClassWizEngine.SolveLinearSystem(new double[,] { { 1, 1 }, { 2, -1 } }, new double[] { 5, 1 });
        Assert.Equal(2.0, sys[0], 6);
        Assert.Equal(3.0, sys[1], 6);

        string qReal = CasioClassWizEngine.SolveQuadratic(1, -5, 6);
        Assert.Contains("x₁ = 3", qReal);
        Assert.Contains("x₂ = 2", qReal);

        string qComplex = CasioClassWizEngine.SolveQuadratic(1, 0, 1);
        Assert.Contains("i", qComplex);

        string cubic = CasioClassWizEngine.SolveCubic(1, -6, 11, -6);
        Assert.Contains("x₁ = 3", cubic);
        Assert.Contains("x₂ = 2", cubic);
        Assert.Contains("x₃ = 1", cubic);

        string ineq = CasioClassWizEngine.SolveQuadraticInequality(1, -3, 2, "<");
        Assert.Contains("1 < x < 2", ineq);

        string ratio = CasioClassWizEngine.SolveRatio(3, 4, 20);
        Assert.Contains("X = 15", ratio);
    }

    [Fact]
    public void ClassWiz_V110_ExtendedFx580VnxFunctions_WorkAccurately()
    {
        // Hyperbolic, DMS, calculus inside evaluator, Euler e preservation under var E
        Assert.Equal(1.0, CasioMathEvaluator.Evaluate("sinh(0) + cosh(0)", true, 0), 6);
        Assert.Equal(0.0, CasioMathEvaluator.Evaluate("atanh(0)", true, 0), 6);
        Assert.Equal(Math.E, CasioMathEvaluator.Evaluate("e^1", true, 0, new Dictionary<string, double> { ["E"] = 5 }), 6);
        Assert.Equal(9.0, CasioMathEvaluator.Evaluate("int(x^2, 0, 3)", true, 0), 4);
        Assert.Equal(15.0, CasioMathEvaluator.Evaluate("sum(x, 1, 5)", true, 0), 6);
        Assert.Equal(12.0, CasioMathEvaluator.Evaluate("diff(x^3, 2)", true, 0), 3);
        Assert.Equal(1.5, CasioMathEvaluator.Evaluate("1°30'0\"", true, 0), 6);

        // Pol & Rec
        var pol = CasioClassWizExtended.ComputePol(3, 4, true);
        Assert.Equal(5.0, pol.R, 6);
        var rec = CasioClassWizExtended.ComputeRec(2, 60, true);
        Assert.Equal(1.0, rec.X, 6);
        Assert.Equal(Math.Sqrt(3), rec.Y, 6);

        // Mixed fraction, Engineering, Base-N Bitwise
        Assert.Contains("2 3/4", CasioClassWizExtended.ToMixedFractionString(2.75));
        string bit = CasioClassWizExtended.ComputeBaseNOperation("1100", 2, "1010", 2, "AND");
        Assert.Contains("DEC: 8", bit);

        // 3x3 Matrix Determinant & Inverse
        double[,] m3 = { { 1, 2, 3 }, { 0, 1, 4 }, { 5, 6, 0 } };
        Assert.Equal(1.0, CasioClassWizEngine.Determinant(m3), 6);
        var inv3 = CasioClassWizEngine.InverseMatrix(m3);
        var eye3 = CasioClassWizEngine.MultiplyMatrix(m3, inv3);
        Assert.Equal(1.0, eye3[1, 1], 5);
        Assert.Equal(0.0, eye3[0, 2], 5);

        // 2-Variable Linear Regression
        string reg = CasioClassWizExtended.ComputeStatistics2VarRegression(new double[] { 1, 2, 3 }, new double[] { 3, 5, 7 }, "Linear");
        Assert.Contains("a = 1", reg);
        Assert.Contains("b = 2", reg);
        Assert.Contains("r = 1", reg);

        // Extended Distributions
        Assert.Equal(0.0, CasioClassWizExtended.InverseNormalCdf(0.5, 0, 1), 6);
        Assert.Equal(1.96, CasioClassWizExtended.InverseNormalCdf(0.975, 0, 1), 2);
        Assert.Equal(0.75, CasioClassWizExtended.BinomialCdf(1, 2, 0.5), 6);
        Assert.Equal(Math.Exp(-1), CasioClassWizExtended.PoissonCdf(0, 1), 6);

        // Quartic (x-1)(x-2)(x-3)(x-4)=0 & Cubic Inequality (x-1)(x-2)(x-3)>0
        string q4 = CasioClassWizExtended.SolveQuartic(1, -10, 35, -50, 24);
        Assert.Contains("4", q4);
        Assert.Contains("3", q4);
        Assert.Contains("2", q4);
        Assert.Contains("1", q4);

        string ineq3 = CasioClassWizExtended.SolveCubicInequality(1, -6, 11, -6, ">");
        Assert.Contains("1 < x < 2", ineq3);
        Assert.Contains("x > 3", ineq3);

        // Verify TRUE/FALSE & Spreadsheet A1:D5
        var vTrue = CasioClassWizExtended.EvaluateVerify("sin(30)^2 + cos(30)^2", "=", "1", true, 0);
        Assert.True(vTrue.IsTrue);
        var sheet = CasioClassWizExtended.EvaluateSpreadsheet(new Dictionary<string, string>
        {
            ["A1"] = "2",
            ["A2"] = "4",
            ["A3"] = "=SUM(A1:A2)",
            ["B1"] = "=A3*3"
        }, true);
        Assert.Equal(6.0, sheet["A3"], 6);
        Assert.Equal(18.0, sheet["B1"], 6);
    }
}
