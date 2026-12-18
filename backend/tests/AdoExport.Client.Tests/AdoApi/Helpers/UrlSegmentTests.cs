using AdoExport.Client.AdoApi.Helpers;

namespace AdoExport.Client.Tests.AdoApi.Helpers;

public class UrlSegmentTests
{
    [TestCase("contoso-dev", "contoso-dev")]
    [TestCase("aad.AAAA-bbb_c", "aad.AAAA-bbb_c")]
    [TestCase("a/b", "a%2Fb")]
    [TestCase("a?b#c", "a%3Fb%23c")]
    [TestCase("a b", "a%20b")]
    [TestCase("a%2Fb", "a%252Fb")]
    [TestCase("../x", "..%2Fx")]
    [TestCase("a..b", "a..b")]
    [TestCase("ä", "%C3%A4")]
    public void Escape_keeps_the_value_in_one_segment(string value, string expected)
    {
        UrlSegment.Escape(value).Should().Be(expected);
    }

    [TestCase(".")]
    [TestCase("..")]
    [TestCase("")]
    [TestCase("  ")]
    public void Escape_refuses_values_that_would_change_the_path(string value)
    {
        FluentActions.Invoking(() => UrlSegment.Escape(value)).Should().Throw<ArgumentException>();
    }

    [Test]
    public void Escape_refuses_null()
    {
        FluentActions.Invoking(() => UrlSegment.Escape(null!)).Should().Throw<ArgumentNullException>();
    }
}
