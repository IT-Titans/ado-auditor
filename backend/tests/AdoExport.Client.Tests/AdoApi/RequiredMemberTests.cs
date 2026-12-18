using AdoExport.Client.AdoApi;

namespace AdoExport.Client.Tests.AdoApi;

public class RequiredMemberTests
{
    [Test]
    public void Text_returns_the_value_when_it_holds_text()
    {
        RequiredMember.Text("aad.ada", "user", "descriptor").Should().Be("aad.ada");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Text_names_the_entry_and_the_member_when_the_value_is_missing(string? value)
    {
        var thrown = FluentActions.Invoking(() => RequiredMember.Text(value, "user", "descriptor"))
            .Should().Throw<IncompleteAnswerException>().Which;

        thrown.Entry.Should().Be("user");
        thrown.Member.Should().Be("descriptor");
    }
}