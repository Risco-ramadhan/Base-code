using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;

namespace EnterpriseBase.Infrastructure.Services;

// =============================================================================
// 1. Safe Recursive-Descent Payroll Formula Evaluator (Zero eval / Zero Reflection)
// =============================================================================
public static class SafeFormulaEvaluator
{
    public static readonly string[] KnownVariables =
    [
        "BASIC_SALARY", "FIXED_ALLOWANCES", "FIXED_WAGE",
        "WORK_DAYS_IN_PERIOD", "ATTENDANCE_DAYS", "LATE_MINUTES",
        "ABSENT_DAYS", "UNPAID_LEAVE_DAYS", "OT_INDEX_UNITS",
        "OT_MEAL_COUNT", "RETRO_OT_INDEX_UNITS", "RETRO_WORKED_MINUTES",
        "TENURE_MONTHS", "PRORATE_FACTOR"
    ];

    public static decimal Evaluate(string expression, IReadOnlyDictionary<string, decimal> variables)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return 0m;
        if (expression.Length > 500)
            throw new ValidationException("Formula expression exceeds maximum length of 500 characters.");

        var parser = new Parser(expression, variables);
        var result = parser.ParseExpression();
        parser.SkipWhitespace();
        if (!parser.IsAtEnd)
            throw new ValidationException($"Unexpected token near position {parser.Position} in formula '{expression}'.");
        return result;
    }

    public static (bool IsValid, decimal Result, string? Error) TryEvaluate(
        string expression, IReadOnlyDictionary<string, decimal> variables)
    {
        try
        {
            return (true, Evaluate(expression, variables), null);
        }
        catch (Exception ex)
        {
            return (false, 0m, ex.Message);
        }
    }

    private sealed class Parser(string src, IReadOnlyDictionary<string, decimal> vars)
    {
        private int _pos;
        private int _depth;
        public int Position => _pos;
        public bool IsAtEnd => _pos >= src.Length;

        public void SkipWhitespace()
        {
            while (_pos < src.Length && char.IsWhiteSpace(src[_pos])) _pos++;
        }

        public decimal ParseExpression()
        {
            if (++_depth > 40) throw new ValidationException("Formula nesting too deep.");
            try { return ParseComparison(); }
            finally { _depth--; }
        }

        private decimal ParseComparison()
        {
            var left = ParseAdditive();
            SkipWhitespace();
            if (Match(">=")) return left >= ParseAdditive() ? 1m : 0m;
            if (Match("<=")) return left <= ParseAdditive() ? 1m : 0m;
            if (Match("==")) return left == ParseAdditive() ? 1m : 0m;
            if (Match("!=")) return left != ParseAdditive() ? 1m : 0m;
            if (Match(">")) return left > ParseAdditive() ? 1m : 0m;
            if (Match("<")) return left < ParseAdditive() ? 1m : 0m;
            return left;
        }

        private decimal ParseAdditive()
        {
            var left = ParseMultiplicative();
            while (true)
            {
                SkipWhitespace();
                if (Match("+")) left += ParseMultiplicative();
                else if (Match("-")) left -= ParseMultiplicative();
                else break;
            }
            return left;
        }

        private decimal ParseMultiplicative()
        {
            var left = ParseUnary();
            while (true)
            {
                SkipWhitespace();
                if (Match("*")) left *= ParseUnary();
                else if (Match("/"))
                {
                    var right = ParseUnary();
                    left = right == 0m ? 0m : left / right;
                }
                else break;
            }
            return left;
        }

        private decimal ParseUnary()
        {
            SkipWhitespace();
            if (Match("-")) return -ParseUnary();
            if (Match("+")) return ParseUnary();
            return ParsePrimary();
        }

        private decimal ParsePrimary()
        {
            SkipWhitespace();
            if (Match("("))
            {
                var inner = ParseExpression();
                SkipWhitespace();
                if (!Match(")")) throw new ValidationException("Missing closing parenthesis ')' in formula.");
                return inner;
            }

            if (_pos < src.Length && (char.IsDigit(src[_pos]) || src[_pos] == '.'))
            {
                var start = _pos;
                while (_pos < src.Length && (char.IsDigit(src[_pos]) || src[_pos] == '.')) _pos++;
                var numStr = src[start.._pos];
                if (!decimal.TryParse(numStr, NumberStyles.Number, CultureInfo.InvariantCulture, out var val))
                    throw new ValidationException($"Invalid number '{numStr}' in formula.");
                return val;
            }

            if (_pos < src.Length && (char.IsLetter(src[_pos]) || src[_pos] == '_'))
            {
                var start = _pos;
                while (_pos < src.Length && (char.IsLetterOrDigit(src[_pos]) || src[_pos] == '_')) _pos++;
                var ident = src[start.._pos].ToUpperInvariant();
                SkipWhitespace();

                if (Match("("))
                    return ParseFunction(ident);

                if (vars.TryGetValue(ident, out var v))
                    return v;

                throw new ValidationException($"Unknown formula variable '{ident}'.");
            }

            throw new ValidationException($"Unexpected character at position {_pos} in formula.");
        }

        private decimal ParseFunction(string name)
        {
            var args = new List<decimal>();
            SkipWhitespace();
            if (!Match(")"))
            {
                while (true)
                {
                    args.Add(ParseExpression());
                    SkipWhitespace();
                    if (Match(",")) continue;
                    if (Match(")")) break;
                    throw new ValidationException($"Expected ',' or ')' in function {name}().");
                }
            }

            return name switch
            {
                "ROUND" when args.Count is 1 or 2 => Math.Round(args[0], args.Count == 2 ? (int)args[1] : 0, MidpointRounding.AwayFromZero),
                "FLOOR" when args.Count == 1 => Math.Floor(args[0]),
                "CEIL" when args.Count == 1 => Math.Ceiling(args[0]),
                "MIN" when args.Count == 2 => Math.Min(args[0], args[1]),
                "MAX" when args.Count == 2 => Math.Max(args[0], args[1]),
                "ABS" when args.Count == 1 => Math.Abs(args[0]),
                "IF" when args.Count == 3 => args[0] != 0m ? args[1] : args[2],
                _ => throw new ValidationException($"Unsupported function or invalid argument count: {name}({args.Count}).")
            };
        }

        private bool Match(string token)
        {
            if (src.AsSpan(_pos).StartsWith(token, StringComparison.Ordinal))
            {
                _pos += token.Length;
                return true;
            }
            return false;
        }
    }
}

// =============================================================================
// 2. Data-Driven Official Indonesia Statutory Defaults (PP 58/2023 TER, Pasal 17, PTKP, BPJS)
// =============================================================================
public sealed record TaxBracket(decimal MaxIncome, decimal Rate); // MaxIncome = -1 means infinity

public sealed class TerRuleConfig
{
    public List<TaxBracket> A { get; set; } = [];
    public List<TaxBracket> B { get; set; } = [];
    public List<TaxBracket> C { get; set; } = [];
}

public sealed class Pasal17Config
{
    public decimal BiayaJabatanRate { get; set; } = 0.05m;
    public decimal BiayaJabatanMonthlyCap { get; set; } = 500_000m;
    public decimal BiayaJabatanAnnualCap { get; set; } = 6_000_000m;
    public List<TaxBracket> Brackets { get; set; } = [];
}

public sealed class BpjsRatesConfig
{
    public decimal KesCap { get; set; } = 12_000_000m;
    public decimal KesEmployerRate { get; set; } = 0.04m;
    public decimal KesEmployeeRate { get; set; } = 0.01m;
    public Dictionary<string, decimal> JkkRates { get; set; } = new()
    {
        ["1"] = 0.0024m, ["2"] = 0.0054m, ["3"] = 0.0089m, ["4"] = 0.0127m, ["5"] = 0.0174m
    };
    public decimal JkmEmployerRate { get; set; } = 0.0030m;
    public decimal JhtEmployerRate { get; set; } = 0.0370m;
    public decimal JhtEmployeeRate { get; set; } = 0.0200m;
    public decimal JpCap { get; set; } = 10_547_400m;
    public decimal JpEmployerRate { get; set; } = 0.0200m;
    public decimal JpEmployeeRate { get; set; } = 0.0100m;
}

public static class IndonesiaStatutoryDefaults
{
    // Official PP 58/2023 TER A, B, C brackets (monthly gross in IDR -> rate fraction)
    public static readonly string TerJson = JsonSerializer.Serialize(new TerRuleConfig
    {
        A =
        [
            new(5_400_000, 0m), new(5_650_000, 0.0025m), new(5_950_000, 0.005m), new(6_300_000, 0.0075m),
            new(6_750_000, 0.01m), new(7_500_000, 0.0125m), new(8_550_000, 0.015m), new(9_650_000, 0.0175m),
            new(10_050_000, 0.02m), new(10_350_000, 0.0225m), new(10_700_000, 0.025m), new(11_050_000, 0.03m),
            new(11_600_000, 0.035m), new(12_500_000, 0.04m), new(13_750_000, 0.05m), new(15_100_000, 0.06m),
            new(16_950_000, 0.07m), new(19_750_000, 0.08m), new(24_150_000, 0.09m), new(26_450_000, 0.10m),
            new(28_000_000, 0.11m), new(30_050_000, 0.12m), new(32_400_000, 0.13m), new(35_400_000, 0.14m),
            new(39_100_000, 0.15m), new(43_850_000, 0.16m), new(47_800_000, 0.17m), new(51_400_000, 0.18m),
            new(56_300_000, 0.19m), new(62_200_000, 0.20m), new(68_600_000, 0.21m), new(77_500_000, 0.22m),
            new(89_000_000, 0.23m), new(103_000_000, 0.24m), new(125_000_000, 0.25m), new(157_000_000, 0.26m),
            new(206_000_000, 0.27m), new(337_000_000, 0.28m), new(454_000_000, 0.29m), new(550_000_000, 0.30m),
            new(695_000_000, 0.31m), new(910_000_000, 0.32m), new(1_400_000_000, 0.33m), new(-1, 0.34m)
        ],
        B =
        [
            new(6_200_000, 0m), new(6_500_000, 0.0025m), new(6_850_000, 0.005m), new(7_300_000, 0.0075m),
            new(9_200_000, 0.01m), new(10_750_000, 0.015m), new(11_250_000, 0.02m), new(11_600_000, 0.025m),
            new(12_600_000, 0.03m), new(13_600_000, 0.04m), new(14_950_000, 0.05m), new(16_400_000, 0.06m),
            new(18_450_000, 0.07m), new(21_850_000, 0.08m), new(26_000_000, 0.09m), new(27_700_000, 0.10m),
            new(29_350_000, 0.11m), new(31_450_000, 0.12m), new(33_950_000, 0.13m), new(37_100_000, 0.14m),
            new(41_100_000, 0.15m), new(45_800_000, 0.16m), new(49_500_000, 0.17m), new(53_800_000, 0.18m),
            new(58_500_000, 0.19m), new(64_000_000, 0.20m), new(71_000_000, 0.21m), new(80_000_000, 0.22m),
            new(93_000_000, 0.23m), new(109_000_000, 0.24m), new(129_000_000, 0.25m), new(163_000_000, 0.26m),
            new(211_000_000, 0.27m), new(374_000_000, 0.28m), new(459_000_000, 0.29m), new(555_000_000, 0.30m),
            new(704_000_000, 0.31m), new(957_000_000, 0.32m), new(1_405_000_000, 0.33m), new(-1, 0.34m)
        ],
        C =
        [
            new(6_600_000, 0m), new(6_950_000, 0.0025m), new(7_350_000, 0.005m), new(7_800_000, 0.0075m),
            new(8_850_000, 0.01m), new(9_800_000, 0.0125m), new(10_950_000, 0.015m), new(11_200_000, 0.0175m),
            new(12_050_000, 0.02m), new(12_950_000, 0.03m), new(14_150_000, 0.04m), new(15_550_000, 0.05m),
            new(17_050_000, 0.06m), new(19_500_000, 0.07m), new(22_700_000, 0.08m), new(26_600_000, 0.09m),
            new(28_100_000, 0.10m), new(30_100_000, 0.11m), new(32_600_000, 0.12m), new(35_400_000, 0.13m),
            new(38_900_000, 0.14m), new(43_000_000, 0.15m), new(47_400_000, 0.16m), new(51_200_000, 0.17m),
            new(55_800_000, 0.18m), new(60_400_000, 0.19m), new(66_700_000, 0.20m), new(74_500_000, 0.21m),
            new(83_200_000, 0.22m), new(95_600_000, 0.23m), new(110_000_000, 0.24m), new(134_000_000, 0.25m),
            new(169_000_000, 0.26m), new(221_000_000, 0.27m), new(390_000_000, 0.28m), new(463_000_000, 0.29m),
            new(561_000_000, 0.30m), new(709_000_000, 0.31m), new(965_000_000, 0.32m), new(1_419_000_000, 0.33m),
            new(-1, 0.34m)
        ]
    });

    public static readonly string Pasal17Json = JsonSerializer.Serialize(new Pasal17Config
    {
        BiayaJabatanRate = 0.05m,
        BiayaJabatanMonthlyCap = 500_000m,
        BiayaJabatanAnnualCap = 6_000_000m,
        Brackets =
        [
            new(60_000_000, 0.05m),
            new(250_000_000, 0.15m),
            new(500_000_000, 0.25m),
            new(5_000_000_000, 0.30m),
            new(-1, 0.35m)
        ]
    });

    public static readonly string PtkpJson = JsonSerializer.Serialize(new Dictionary<string, decimal>
    {
        ["TK/0"] = 54_000_000m,
        ["TK/1"] = 58_500_000m,
        ["TK/2"] = 63_000_000m,
        ["TK/3"] = 67_500_000m,
        ["K/0"] = 58_500_000m,
        ["K/1"] = 63_000_000m,
        ["K/2"] = 67_500_000m,
        ["K/3"] = 72_000_000m
    });

    public static readonly string BpjsJson = JsonSerializer.Serialize(new BpjsRatesConfig());
}

// =============================================================================
// 3. BPJS Calculation Engine
// =============================================================================
public sealed record BpjsResult(
    decimal KesEmployee,
    decimal JhtEmployee,
    decimal JpEmployee,
    decimal KesEmployer,
    decimal JkkEmployer,
    decimal JkmEmployer,
    decimal JhtEmployer,
    decimal JpEmployer)
{
    public decimal TaxableEmployerAdditions => KesEmployer + JkkEmployer + JkmEmployer;
    public decimal TotalEmployer => KesEmployer + JkkEmployer + JkmEmployer + JhtEmployer + JpEmployer;
    public decimal TotalEmployee => KesEmployee + JhtEmployee + JpEmployee;
}

public sealed class BpjsCalculationService
{
    public BpjsResult Calculate(
        BpjsRatesConfig rates,
        decimal bpjsBaseWage,
        int jkkRiskGroup,
        bool kesEnabled = true,
        bool jhtEnabled = true,
        bool jpEnabled = true)
    {
        if (bpjsBaseWage <= 0m)
            return new BpjsResult(0, 0, 0, 0, 0, 0, 0, 0);

        var kesBase = Math.Min(bpjsBaseWage, rates.KesCap);
        var jpBase = Math.Min(bpjsBaseWage, rates.JpCap);
        var riskKey = Math.Clamp(jkkRiskGroup, 1, 5).ToString(CultureInfo.InvariantCulture);
        var jkkRate = rates.JkkRates.TryGetValue(riskKey, out var r) ? r : 0.0024m;

        decimal kesEmp = kesEnabled ? RoundIdr(kesBase * rates.KesEmployeeRate) : 0m;
        decimal kesEr = kesEnabled ? RoundIdr(kesBase * rates.KesEmployerRate) : 0m;
        decimal jkkEr = RoundIdr(bpjsBaseWage * jkkRate);
        decimal jkmEr = RoundIdr(bpjsBaseWage * rates.JkmEmployerRate);
        decimal jhtEmp = jhtEnabled ? RoundIdr(bpjsBaseWage * rates.JhtEmployeeRate) : 0m;
        decimal jhtEr = jhtEnabled ? RoundIdr(bpjsBaseWage * rates.JhtEmployerRate) : 0m;
        decimal jpEmp = jpEnabled ? RoundIdr(jpBase * rates.JpEmployeeRate) : 0m;
        decimal jpEr = jpEnabled ? RoundIdr(jpBase * rates.JpEmployerRate) : 0m;

        return new BpjsResult(kesEmp, jhtEmp, jpEmp, kesEr, jkkEr, jkmEr, jhtEr, jpEr);
    }

    private static decimal RoundIdr(decimal val) => Math.Round(val, 0, MidpointRounding.AwayFromZero);
}

// =============================================================================
// 4. PPh 21 Engine (PP 58/2023 TER A/B/C + December Pasal 17 + Gross-Up Solver)
// =============================================================================
public sealed record Pph21Result(
    string TerCategory,
    decimal TerRatePercent,
    decimal TaxAllowanceGrossUp,
    decimal TaxableGross,
    decimal Pph21Amount,
    string TraceSummary);

public sealed class Pph21CalculationService
{
    public static string MapPtkpToTerCategory(string? ptkpStatus) => (ptkpStatus ?? "TK/0").Trim().ToUpperInvariant() switch
    {
        "TK/0" or "TK/1" or "K/0" => "A",
        "TK/2" or "TK/3" or "K/1" or "K/2" => "B",
        "K/3" => "C",
        _ => "A"
    };

    public Pph21Result Calculate(
        TerRuleConfig terConfig,
        Pasal17Config pasal17,
        IReadOnlyDictionary<string, decimal> ptkpTable,
        string ptkpStatus,
        string taxMethod, // Gross | GrossUp | Net
        decimal baseTaxableGross, // taxable earnings + employer Kes/JKK/JKM
        bool isFinalTaxPeriod,
        int monthsWorkedInYear = 12,
        decimal ytdGrossBefore = 0m,
        decimal ytdJhtJpEmployeeBefore = 0m,
        decimal currentJhtJpEmployee = 0m,
        decimal ytdPph21PaidBefore = 0m,
        decimal sameMonthPriorGross = 0m,
        decimal sameMonthPriorTax = 0m)
    {
        var isGrossUp = taxMethod.Equals("GrossUp", StringComparison.OrdinalIgnoreCase);

        if (!isFinalTaxPeriod)
        {
            var cat = MapPtkpToTerCategory(ptkpStatus);
            var brackets = cat switch { "B" => terConfig.B, "C" => terConfig.C, _ => terConfig.A };

            decimal allowance = 0m;
            decimal tax = 0m;
            decimal rate = 0m;
            decimal combinedBase = sameMonthPriorGross + baseTaxableGross;

            if (!isGrossUp)
            {
                rate = LookupTerRate(brackets, combinedBase);
                var totalMonthTax = Math.Floor(combinedBase * rate);
                tax = Math.Max(0m, totalMonthTax - sameMonthPriorTax);
            }
            else
            {
                // Exact closed-form TER Gross-Up solver (zero oscillation across step-function tier boundaries)
                (allowance, tax, rate) = SolveTerGrossUpExact(brackets, baseTaxableGross, sameMonthPriorGross, sameMonthPriorTax);
            }

            var finalGross = baseTaxableGross + allowance;
            var aggNote = sameMonthPriorGross > 0m ? $" (agg w/ prior IDR {sameMonthPriorGross:N0}, less tax IDR {sameMonthPriorTax:N0})" : "";
            return new Pph21Result(
                cat,
                Math.Round(rate * 100m, 2),
                allowance,
                finalGross,
                tax,
                $"TER {cat} ({rate * 100m:0.##}%) × IDR {sameMonthPriorGross + finalGross:N0}{aggNote} = IDR {tax:N0} [{taxMethod}]");
        }
        else
        {
            var ptkpAnnual = ptkpTable.TryGetValue((ptkpStatus ?? "TK/0").ToUpperInvariant(), out var p) ? p : 54_000_000m;
            var months = Math.Clamp(monthsWorkedInYear, 1, 12);
            var maxBiayaJabatan = Math.Min(pasal17.BiayaJabatanAnnualCap, pasal17.BiayaJabatanMonthlyCap * months);

            decimal ComputeFinalTax(decimal grossAllowance)
            {
                var ytdGross = ytdGrossBefore + baseTaxableGross + grossAllowance;
                var biayaJabatan = Math.Min(ytdGross * pasal17.BiayaJabatanRate, maxBiayaJabatan);
                var netto = Math.Max(0m, ytdGross - biayaJabatan - ytdJhtJpEmployeeBefore - currentJhtJpEmployee);
                var pkpRaw = Math.Max(0m, netto - ptkpAnnual);
                var pkp = Math.Floor(pkpRaw / 1000m) * 1000m; // rounded down to nearest Rp 1.000
                var annualTax = ComputeProgressive(pasal17.Brackets, pkp);
                return annualTax - ytdPph21PaidBefore;
            }

            decimal allowance = 0m;
            decimal tax;
            if (!isGrossUp)
            {
                tax = ComputeFinalTax(0m);
            }
            else
            {
                tax = 0m;
                for (int i = 0; i < 30; i++)
                {
                    var nextTax = Math.Max(0m, ComputeFinalTax(allowance));
                    if (Math.Abs(nextTax - allowance) <= 1m)
                    {
                        allowance = nextTax;
                        tax = ComputeFinalTax(allowance);
                        break;
                    }
                    allowance = nextTax;
                    tax = nextTax;
                }
            }

            var finalGross = baseTaxableGross + allowance;
            return new Pph21Result(
                "Pasal17",
                0m,
                allowance,
                finalGross,
                Math.Round(tax, 0, MidpointRounding.AwayFromZero),
                $"Final Pasal 17 (PTKP IDR {ptkpAnnual:N0}, {months}m, YTD Gross IDR {ytdGrossBefore + finalGross:N0}) − Paid IDR {ytdPph21PaidBefore:N0} = IDR {tax:N0} [{taxMethod}]");
        }
    }

    private static (decimal Allowance, decimal Tax, decimal Rate) SolveTerGrossUpExact(
        List<TaxBracket> brackets,
        decimal baseTaxableGross,
        decimal sameMonthPriorGross,
        decimal sameMonthPriorTax)
    {
        if (baseTaxableGross <= 0m || brackets.Count == 0)
            return (0m, 0m, 0m);

        decimal prevMax = 0m;
        decimal? bestAllowance = null;
        decimal bestTax = 0m;
        decimal bestRate = 0m;

        // Solve: G = sameMonthPriorGross + baseTaxableGross + A
        //        A = Floor(G * r) - sameMonthPriorTax
        // Closed-form: G = (sameMonthPriorGross + baseTaxableGross - sameMonthPriorTax) / (1 - r)
        var effectiveNetTarget = sameMonthPriorGross + baseTaxableGross - sameMonthPriorTax;

        foreach (var b in brackets)
        {
            var r = b.Rate;
            var lowerBound = prevMax + 1m;
            var upperBound = b.MaxIncome < 0 ? decimal.MaxValue : b.MaxIncome;

            decimal candidateG = r < 1m ? Math.Floor(effectiveNetTarget / (1m - r)) : upperBound;
            if (candidateG < lowerBound)
                candidateG = lowerBound;

            // Test candidateG and its immediate neighbors (+0, +1, +2) for exact Floor() identity
            for (decimal delta = 0m; delta <= 2m; delta++)
            {
                var g = candidateG + delta;
                if (g < sameMonthPriorGross + baseTaxableGross) continue;
                if (g > upperBound) break;
                if (LookupTerRate(brackets, g) != r) continue;

                var totalTax = Math.Floor(g * r);
                var runTax = Math.Max(0m, totalTax - sameMonthPriorTax);
                var allowance = g - (sameMonthPriorGross + baseTaxableGross);

                if (allowance == runTax)
                    return (allowance, runTax, r);

                // Fallback for step-boundary gap where no integer satisfies A == runTax strictly:
                // pick smallest A >= runTax so employee net is never reduced by tax jump.
                if (allowance >= runTax && (!bestAllowance.HasValue || allowance < bestAllowance.Value))
                {
                    bestAllowance = allowance;
                    bestTax = runTax;
                    bestRate = r;
                }
            }

            if (b.MaxIncome >= 0) prevMax = b.MaxIncome;
        }

        if (bestAllowance.HasValue)
            return (bestAllowance.Value, bestTax, bestRate);

        var fallbackRate = LookupTerRate(brackets, sameMonthPriorGross + baseTaxableGross);
        var fallbackTax = Math.Max(0m, Math.Floor((sameMonthPriorGross + baseTaxableGross) * fallbackRate) - sameMonthPriorTax);
        return (fallbackTax, fallbackTax, fallbackRate);
    }

    private static decimal LookupTerRate(List<TaxBracket> brackets, decimal monthlyGross)
    {
        if (monthlyGross <= 0m || brackets.Count == 0) return 0m;
        foreach (var b in brackets)
        {
            if (b.MaxIncome < 0 || monthlyGross <= b.MaxIncome)
                return b.Rate;
        }
        return brackets.Last().Rate;
    }

    private static decimal ComputeProgressive(List<TaxBracket> brackets, decimal pkp)
    {
        if (pkp <= 0m || brackets.Count == 0) return 0m;
        decimal remaining = pkp;
        decimal prevCap = 0m;
        decimal total = 0m;

        foreach (var b in brackets)
        {
            if (remaining <= 0m) break;
            var span = b.MaxIncome < 0 ? remaining : Math.Max(0m, b.MaxIncome - prevCap);
            var take = Math.Min(remaining, span);
            total += take * b.Rate;
            remaining -= take;
            if (b.MaxIncome >= 0) prevCap = b.MaxIncome;
        }
        return Math.Round(total, 0, MidpointRounding.AwayFromZero);
    }
}

// =============================================================================
// 5. Export Helpers (Bank CSV, Coretax CSV, GL CSV, Printable HTML Payslip)
// =============================================================================
public static class PayrollExportHelper
{
    public static string EscapeCsv(string? value, string delimiter = ",")
    {
        var s = value ?? string.Empty;
        // Neutralize Excel/Calc CSV Formula Injection (=, +, -, @, \t, \r) on non-numeric text values
        if (s.Length > 0 &&
            (s[0] is '=' or '+' or '-' or '@' or '\t' or '\r') &&
            !decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
        {
            s = "'" + s;
        }
        if (s.Contains('"') || s.Contains(delimiter) || s.Contains('\n') || s.Contains('\r'))
            return $"\"{s.Replace("\"", "\"\"")}\"";
        return s;
    }

    public static string BuildBankCsv(HrisBankExportTemplate template, IEnumerable<HrisPayrollRunItem> items, string periodCode)
    {
        var delim = string.IsNullOrEmpty(template.Delimiter) ? "," : template.Delimiter;
        var cols = ParseColumns(template.ColumnsConfigJson);
        var sb = new StringBuilder();

        if (template.IncludeHeader)
            sb.AppendLine(string.Join(delim, cols.Select(c => EscapeCsv(c.Header, delim))));

        foreach (var item in items.Where(i => i.NetPay > 0))
        {
            var vals = cols.Select(c => c.Field switch
            {
                "EmployeeNumber" => item.EmployeeNumber,
                "EmployeeName" => item.EmployeeName,
                "BankName" => item.BankName ?? "",
                "BankAccountNumber" => item.BankAccountNumber ?? "",
                "BankAccountHolder" => item.BankAccountHolder ?? item.EmployeeName,
                "NetPay" => item.NetPay.ToString("0", CultureInfo.InvariantCulture),
                "Reference" => $"PAY-{periodCode}-{item.EmployeeNumber}",
                "Currency" => "IDR",
                _ => ""
            });
            sb.AppendLine(string.Join(delim, vals.Select(v => EscapeCsv(v, delim))));
        }

        return sb.ToString();
    }

    public static string BuildCoretaxCsv(IEnumerable<HrisPayrollRunItem> items, int year, int month)
    {
        var sb = new StringBuilder();
        sb.AppendLine("TaxYear,TaxMonth,EmployeeNumber,EmployeeName,NPWP,PTKP,TerCategory,GrossEarnings,TerRatePercent,Pph21Amount,TaxMethod");
        foreach (var i in items)
        {
            sb.AppendLine(string.Join(",",
                year, month,
                EscapeCsv(i.EmployeeNumber),
                EscapeCsv(i.EmployeeName),
                EscapeCsv(i.TaxId ?? ""),
                EscapeCsv(i.PtkpStatus),
                EscapeCsv(i.TerCategory),
                i.GrossEarnings.ToString("0", CultureInfo.InvariantCulture),
                i.TerRatePercent.ToString("0.00", CultureInfo.InvariantCulture),
                i.Pph21Amount.ToString("0", CultureInfo.InvariantCulture),
                EscapeCsv(i.TaxCalculationMethod)));
        }
        return sb.ToString();
    }

    public static string BuildGlCsv(IEnumerable<HrisPayrollGlJournalLine> lines, string docNumber)
    {
        var sb = new StringBuilder();
        sb.AppendLine("DocumentNumber,CostCenterCode,AccountCode,AccountName,EntryType,Amount,Description");
        foreach (var l in lines)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsv(docNumber),
                EscapeCsv(l.CostCenterCode ?? "GENERAL"),
                EscapeCsv(l.AccountCode),
                EscapeCsv(l.AccountName),
                EscapeCsv(l.EntryType),
                l.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                EscapeCsv(l.Description ?? "")));
        }
        return sb.ToString();
    }

    public static string BuildPrintablePayslipHtml(
        string companyName,
        string docNumber,
        string periodName,
        DateOnly payDate,
        HrisPayrollRunItem item,
        IReadOnlyList<HrisPayrollRunItemLine> lines)
    {
        string Enc(string? s) => WebUtility.HtmlEncode(s ?? "—");
        string Money(decimal v) => $"Rp {v:N0}";

        var earnings = lines.Where(l => l.ComponentType is "Earning" or "BenefitInKind").ToList();
        var deductions = lines.Where(l => l.ComponentType == "Deduction").ToList();
        var employer = lines.Where(l => l.ComponentType == "EmployerContribution").ToList();

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'/>");
        sb.AppendLine($"<title>Payslip {Enc(item.EmployeeNumber)} - {Enc(periodName)}</title>");
        sb.AppendLine("<style>body{font-family:'IBM Plex Sans',Segoe UI,Arial,sans-serif;color:#18181B;margin:32px;font-size:13px}.wrap{max-width:760px;margin:0 auto;border:1px solid #E4E4E7;padding:28px}h1{font-size:18px;margin:0}.mono{font-family:'IBM Plex Mono',Consolas,monospace}.muted{color:#71717A;font-size:12px}.grid{display:grid;grid-template-columns:1fr 1fr;gap:20px;margin-top:20px}table{width:100%;border-collapse:collapse;margin-top:8px}th,td{padding:6px 0;border-bottom:1px solid #F4F4F5;text-align:left}.num{text-align:right;font-variant-numeric:tabular-nums}.total{border-top:2px solid #1E3A5F;font-weight:600;padding-top:8px}.net-box{margin-top:20px;border:1px solid #1E3A5F;padding:14px 18px;display:flex;justify-content:space-between;align-items:center;background:#F8FAFC}@media print{.no-print{display:none}body{margin:0}}</style></head><body>");
        sb.AppendLine("<div class='wrap'>");
        sb.AppendLine($"<div style='display:flex;justify-content:space-between;border-bottom:1px solid #E4E4E7;padding-bottom:14px'><div><h1>{Enc(companyName)}</h1><div class='muted'>PAYSLIP · {Enc(periodName)} · {Enc(docNumber)}</div></div><div style='text-align:right'><div class='mono'>Pay Date: {payDate:yyyy-MM-dd}</div><button class='no-print' onclick='window.print()' style='margin-top:6px;padding:4px 10px;cursor:pointer'>Print / Save PDF</button></div></div>");
        sb.AppendLine($"<div class='grid'><div><div><strong>{Enc(item.EmployeeName)}</strong></div><div class='mono muted'>{Enc(item.EmployeeNumber)} · {Enc(item.JobPositionTitle)}</div><div class='muted'>{Enc(item.OrgUnitName)} (CC: {Enc(item.CostCenterCode)})</div></div><div style='text-align:right'><div class='muted'>PTKP: <span class='mono'>{Enc(item.PtkpStatus)}</span> · Tax: {Enc(item.TaxCalculationMethod)} ({Enc(item.TerCategory)})</div><div class='muted'>NPWP: <span class='mono'>{Enc(item.TaxId)}</span></div><div class='muted'>{Enc(item.BankName)} <span class='mono'>{Enc(item.BankAccountNumber)}</span></div></div></div>");
        sb.AppendLine("<div class='grid'>");
        sb.AppendLine("<div><div style='font-weight:600;margin-bottom:4px'>EARNINGS</div><table>");
        foreach (var l in earnings) sb.AppendLine($"<tr><td>{Enc(l.ComponentName)}</td><td class='num mono'>{Money(l.Amount)}</td></tr>");
        sb.AppendLine($"<tr><td class='total'>Total Gross Earnings</td><td class='num mono total'>{Money(item.GrossEarnings)}</td></tr></table></div>");
        sb.AppendLine("<div><div style='font-weight:600;margin-bottom:4px'>DEDUCTIONS</div><table>");
        foreach (var l in deductions) sb.AppendLine($"<tr><td>{Enc(l.ComponentName)}</td><td class='num mono'>{Money(l.Amount)}</td></tr>");
        sb.AppendLine($"<tr><td class='total'>Total Deductions</td><td class='num mono total'>{Money(item.TotalDeductions)}</td></tr></table></div></div>");
        sb.AppendLine($"<div class='net-box'><div style='font-weight:600'>TAKE HOME PAY (NET)</div><div class='mono' style='font-size:20px;font-weight:700;color:#1E3A5F'>{Money(item.NetPay)}</div></div>");
        if (employer.Count > 0)
        {
            sb.AppendLine("<div style='margin-top:20px'><div class='muted' style='font-weight:600'>EMPLOYER CONTRIBUTIONS (INFORMATIONAL — NOT DEDUCTED)</div><table>");
            foreach (var l in employer) sb.AppendLine($"<tr><td class='muted'>{Enc(l.ComponentName)}</td><td class='num mono muted'>{Money(l.Amount)}</td></tr>");
            sb.AppendLine("</table></div>");
        }
        sb.AppendLine($"<div class='muted' style='margin-top:16px'>Attendance: {item.AttendanceDays}d present · {item.AbsentDays}d absent · {item.UnpaidLeaveDays:0.#}d unpaid · {item.LateMinutes}m late · OT Index: {item.OvertimeIndexUnits:0.##}</div>");
        sb.AppendLine("</div></body></html>");
        return sb.ToString();
    }

    private static List<BankColumnDef> ParseColumns(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<BankColumnDef>>(json) ?? DefaultColumns();
        }
        catch
        {
            return DefaultColumns();
        }
    }

    private static List<BankColumnDef> DefaultColumns() =>
    [
        new("EmployeeNumber", "EMP_NO"),
        new("EmployeeName", "NAME"),
        new("BankName", "BANK"),
        new("BankAccountNumber", "ACCOUNT_NO"),
        new("NetPay", "AMOUNT"),
        new("Currency", "CCY"),
        new("Reference", "REFERENCE")
    ];

    public sealed record BankColumnDef(string Field, string Header);
}
