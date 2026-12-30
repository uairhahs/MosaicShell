using FluentAssertions;
using MosaicShell.Core.Services;
using MosaicShell.Core.Services.Kde;

namespace MosaicShell.Core.Tests
{
    public sealed class KWinActivatePolicyTests
    {
        [Fact]
        public void The_script_names_the_process_the_app_and_the_track()
        {
            string script = KWinActivatePolicy.Script(new AppWindowTarget(57814, "Vivaldi-Stable", "On You"), ":1.7");

            _ = script.Should().Contain("var pid = 57814;")
                .And.Contain("var app = \"vivaldi-stable\";")
                .And.Contain("var title = \"On You\";");
        }

        [Fact]
        public void A_title_from_a_web_page_cannot_break_out_of_its_string()
        {
            string script = KWinActivatePolicy.Script(new AppWindowTarget(null, null, "\"; workspace.slotWindowClose(); //\n\u2028"), ":1.7");

            _ = script.Should().Contain("var pid = 0;").And.Contain("var app = \"\";");
            _ = script.Should().NotContain("\"; workspace").And.NotContain("\u2028");
            _ = script.Split('\n').Should().ContainSingle(l => l.Contains("slotWindowClose"))
                .Which.Trim().Should().StartWith("var title = \"\\u0022;").And.EndWith("\";");
        }
    }
}
