using System.Globalization;
using System.Text.RegularExpressions;
using NCalc;

namespace MosaicShell.Core.Modules.Inlay
{
    /// <summary>Works out a sum as people write it: <c>3 x 4</c>, <c>2^10</c>, <c>18% of 249.99</c>, <c>80 + 20%</c>.</summary>
    public static partial class Sums
    {
        /// <summary>The answer, or null when <paramref name="text"/> is not a sum that can be worked out.</summary>
        /// <param name="text">What was typed.</param>
        /// <param name="culture">Whose decimal separator is used.</param>
        /// <param name="asked">It was marked as a sum, so a single number will do.</param>
        public static string? Solve(string text, CultureInfo culture, bool asked = false)
        {
            string sum = text.Trim().TrimEnd('=').ToLowerInvariant();
            if (sum.Length is 0 or > 200 || !Allowed().IsMatch(sum) || !(asked ? sum.Any(char.IsDigit) : LooksLikeOne().IsMatch(sum)))
            {
                return null;
            }

            try
            {
                Expression expression = new(Translate(sum, culture), ExpressionOptions.IgnoreCaseAtBuiltInFunctions | ExpressionOptions.DecimalAsDefault) { CultureInfo = CultureInfo.InvariantCulture };
                return Write(expression.Evaluate(), culture);
            }
            catch (Exception)
            {
                // Half a sum, a division by zero, a number that is too large: all of them simply have no answer yet.
                return null;
            }
        }

        private static string Translate(string sum, CultureInfo culture)
        {
            string text = sum.Replace('×', '*').Replace('÷', '/').Replace('−', '-').Replace("**", "^", StringComparison.Ordinal);
            text = culture.NumberFormat.NumberDecimalSeparator == ","
                ? DecimalComma().Replace(DotBeforeThousand().Replace(text, ""), ".")
                : CommaBeforeThousand().Replace(text, "");
            text = Times().Replace(text, "*");
            text = PercentOf().Replace(text, "($1/100.0)*");
            // On a calculator, 80 + 20% is a fifth more than 80.
            text = PercentMore().Replace(text, m => $"({m.Groups[1].Value})*(1{m.Groups[2].Value}{m.Groups[3].Value}/100.0)");
            text = Percent().Replace(text, "($1/100.0)");
            // In NCalc ^ is something else, and whole numbers are divided as decimals here.
            return Whole().Replace(text.Replace("^", "**", StringComparison.Ordinal), "$0.0");
        }

        private static string? Write(object? answer, CultureInfo culture)
        {
            double value = Convert.ToDouble(answer, CultureInfo.InvariantCulture);
            if (answer is bool or null || !double.IsFinite(value))
            {
                return null;
            }

            if (answer is decimal exact)
            {
                return exact.ToString("#,0.##########", culture);
            }

            return Math.Abs(value) is >= 1e15 or (> 0 and < 1e-9) ? value.ToString("G10", culture) : value.ToString("#,0.##########", culture);
        }

        [GeneratedRegex(@"^[\d\s.,+\-−*×÷/^%()a-z]+$")]
        private static partial Regex Allowed();

        /// <summary>A digit with something to do to it, or a function.</summary>
        [GeneratedRegex(@"[\d)%]\s*([+\-−*×÷/^]|\*\*)\s*[\d.(a-z]|\d\s*%\s*\d|\d\s*x\s*[\d(]|\d\s*%\s*of\s*\d|^\s*-?\s*(sqrt|sin|cos|tan|abs|round|ln|log10|exp)\s*\(.*\d")]
        private static partial Regex LooksLikeOne();

        [GeneratedRegex(@"(?<=\d),(?=\d)")]
        private static partial Regex DecimalComma();

        [GeneratedRegex(@"(?<=\d)\.(?=\d{3}(\D|$))")]
        private static partial Regex DotBeforeThousand();

        [GeneratedRegex(@"(?<=\d),(?=\d{3}(\D|$))")]
        private static partial Regex CommaBeforeThousand();

        [GeneratedRegex(@"(?<=[\d)])\s*x\s*(?=[\d(])")]
        private static partial Regex Times();

        [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*%\s*of\s+")]
        private static partial Regex PercentOf();

        [GeneratedRegex(@"^(.+?)\s*([+\-])\s*(\d+(?:\.\d+)?)\s*%\s*$")]
        private static partial Regex PercentMore();

        [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*%(?!\s*[\d(])")]
        private static partial Regex Percent();

        [GeneratedRegex(@"(?<![\d.a-z])\d+(?![\d.])")]
        private static partial Regex Whole();
    }
}
