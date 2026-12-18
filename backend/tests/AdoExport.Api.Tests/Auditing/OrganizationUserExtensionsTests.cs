using AdoExport.Api.Auditing;
using AdoExport.Auditing.Model;
using AdoExport.Client.AdoApi;

namespace AdoExport.Api.Tests.Auditing;

[TestFixture]
public class OrganizationUserExtensionsTests
{
    [Test]
    public void DisplayableMetaType_ReturnsTheMetaTypeAsReported()
    {
        var user = new OrganizationUser { Descriptor = "aad.alice", MetaType = "Member" };

        user.DisplayableMetaType().Should().Be("Member");
    }

    [Test]
    public void DisplayableMetaType_WhenNoMetaTypeWasReported_ReturnsUnknown()
    {
        var user = new OrganizationUser { Descriptor = "svc.build", MetaType = null };

        user.DisplayableMetaType().Should().Be("unknown");
    }

    [Test]
    public void DisplayableMetaType_WhenUserIsNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((OrganizationUser)null!).DisplayableMetaType());
    }

    [Test]
    public void TheClientAndTheDomainAgreeOnTheNameOfTheAdministratorsGroup()
    {
        // Both projects have to know the suffix, and neither references the other. This is the one place that sees both.
        OrganizationGroup.OrganizationAdministratorsPrincipalNameSuffix
            .Should().Be(AdoApiClient.OrganizationAdministratorsGroupSuffix);
    }
}