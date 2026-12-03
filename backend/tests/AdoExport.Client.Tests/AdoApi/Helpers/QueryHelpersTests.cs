using AdoExport.Client.AdoApi.Helpers;

namespace AdoExport.Client.Tests.AdoApi.Helpers;

// The expected strings were recorded from the implementation based on
// Microsoft.AspNetCore.Http.QueryString before it was replaced, so they pin the URLs
// sent to Azure DevOps. Do not "fix" an expectation without checking the call sites.
public class QueryHelpersTests
{
    [Test]
    public void AppendsQueryParametersProperlyFormatted()
    {
        QueryHelpers.BuildUrlWithQueryString("https://localhost", new()
        {
            { "continuationToken", null },
            { "someOther-Value", "value with spacing" },
            { "apiVersion", "v1.7" }
        })
            .Should()
            .Be("https://localhost?continuationToken=&someOther-Value=value%20with%20spacing&apiVersion=v1.7");
    }

    [Test]
    public void ReturnsBasePathUnchangedForEmptyDictionary()
    {
        QueryHelpers.BuildUrlWithQueryString("https://localhost/path", new())
            .Should()
            .Be("https://localhost/path");
    }

    [Test]
    public void EmitsKeyWithEmptyValueForNull()
    {
        QueryHelpers.BuildUrlWithQueryString("b", new() { { "k", null } }).Should().Be("b?k=");
    }

    [Test]
    public void EmitsKeyWithEmptyValueForEmptyString()
    {
        QueryHelpers.BuildUrlWithQueryString("b", new() { { "k", "" } }).Should().Be("b?k=");
    }

    [Test]
    public void EmitsEmptyKeyAsIs()
    {
        QueryHelpers.BuildUrlWithQueryString("b", new() { { "", "v" } }).Should().Be("b?=v");
    }

    [Test]
    public void KeepsInsertionOrder()
    {
        QueryHelpers.BuildUrlWithQueryString("b", new() { { "z", "1" }, { "a", "2" }, { "m", "3" } })
            .Should()
            .Be("b?z=1&a=2&m=3");
    }

    [Test]
    public void AppendsAnotherQuestionMarkToABasePathThatAlreadyHasAQuery()
    {
        QueryHelpers.BuildUrlWithQueryString("b?x=1", new() { { "k", "v" } }).Should().Be("b?x=1?k=v");
    }

    [TestCase(" ", "%20")]
    [TestCase("+", "%2B")]
    [TestCase("/", "%2F")]
    [TestCase("=", "%3D")]
    [TestCase("&", "%26")]
    [TestCase("?", "%3F")]
    [TestCase("#", "%23")]
    [TestCase("%", "%25")]
    [TestCase("'", "%27")]
    [TestCase("(", "(")]
    [TestCase(")", ")")]
    [TestCase("*", "*")]
    [TestCase("!", "!")]
    [TestCase("~", "~")]
    [TestCase("ü", "%C3%BC")]
    [TestCase("😀", "%F0%9F%98%80")]
    [TestCase("a-b_c.d", "a-b_c.d")]
    [TestCase(":", "%3A")]
    [TestCase("@", "@")]
    [TestCase("$", "$")]
    [TestCase(",", ",")]
    [TestCase(";", ";")]
    [TestCase("\"", "%22")]
    [TestCase("<", "%3C")]
    [TestCase(">", "%3E")]
    [TestCase("[", "%5B")]
    [TestCase("]", "%5D")]
    [TestCase("{", "%7B")]
    [TestCase("}", "%7D")]
    [TestCase("|", "%7C")]
    [TestCase("\\", "%5C")]
    [TestCase("^", "%5E")]
    [TestCase("`", "%60")]
    [TestCase("é\n", "%C3%A9%0A")]
    [TestCase("a\ud800b", "a%EF%BF%BD%EF%BF%BDb")]
    public void EncodesValuesAndKeysTheSameWay(string raw, string encoded)
    {
        QueryHelpers.BuildUrlWithQueryString("b", new() { { "k", raw } }).Should().Be($"b?k={encoded}");
        QueryHelpers.BuildUrlWithQueryString("b", new() { { raw, "x" } }).Should().Be($"b?{encoded}=x");
    }
}
