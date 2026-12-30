using System.Globalization;
using FluentAssertions;
using MosaicShell.Core.Modules.Inlay;

namespace MosaicShell.Core.Tests
{
    public class SumsTests
    {
        [Theory]
        [InlineData("3 x 4", "12")]
        [InlineData("3x4", "12")]
        [InlineData("7/2", "3.5")]
        [InlineData("2^10", "1,024")]
        [InlineData("2**3", "8")]
        [InlineData("0.1+0.2", "0.3")]
        [InlineData("1,250 + 1", "1,251")]
        [InlineData("18% of 249.99", "44.9982")]
        [InlineData("80 + 20%", "96")]
        [InlineData("80 - 25%", "60")]
        [InlineData("(1 + 2) * 3 =", "9")]
        [InlineData("-4 + 1", "-3")]
        [InlineData("sqrt(16)", "4")]
        [InlineData("10 % 4", "2")]
        public void A_sum_is_worked_out_as_people_write_it(string sum, string answer)
        {
            _ = Sums.Solve(sum, CultureInfo.InvariantCulture).Should().Be(answer);
        }

        [Theory]
        [InlineData("firefox")]
        [InlineData("7zip")]
        [InlineData("42")]
        [InlineData("3 +")]
        [InlineData("1/0")]
        [InlineData("2^99999")]
        [InlineData("")]
        [InlineData("https://example.org/1-2")]
        public void What_is_no_sum_has_no_answer(string text)
        {
            _ = Sums.Solve(text, CultureInfo.InvariantCulture).Should().BeNull();
        }

        [Fact]
        public void A_decimal_comma_is_read_and_written_where_people_use_one()
        {
            _ = Sums.Solve("1.250,5 + 1", CultureInfo.GetCultureInfo("de-DE")).Should().Be("1.251,5");
        }
    }
}
