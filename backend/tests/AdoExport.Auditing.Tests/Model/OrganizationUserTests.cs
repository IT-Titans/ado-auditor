using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Tests.Model;

[TestFixture]
public class OrganizationUserTests
{
    [TestCase("member", null, UserKind.Member, true)]
    [TestCase("Member", null, UserKind.Member, true)]
    [TestCase("guest", null, UserKind.Guest, true)]
    [TestCase("GUEST", "build", UserKind.Guest, true)]
    [TestCase(null, "build", UserKind.BuildIdentity, false)]
    [TestCase(null, "Build", UserKind.BuildIdentity, false)]
    [TestCase(null, "agentpool", UserKind.AgentPoolIdentity, false)]
    [TestCase("member", "build", UserKind.Member, true)]
    [TestCase("service", "build", UserKind.Unknown, false)]
    [TestCase(null, null, UserKind.Unknown, false)]
    [TestCase(null, "contoso", UserKind.Unknown, false)]
    public void Kind_IsDerivedFromTheMetaTypeAndTheDomain(string? metaType, string? domain, UserKind expected, bool isRealUser)
    {
        var user = TestData.User(metaType: metaType, domain: domain);

        user.Kind.Should().Be(expected);
        user.IsRealUser.Should().Be(isRealUser);
    }
}