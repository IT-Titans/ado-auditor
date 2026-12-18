using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Tests.Model;

[TestFixture]
public class OrganizationGroupTests
{
    [TestCase("[contoso]\\Project Collection Administrators", true)]
    [TestCase("[contoso]\\project collection administrators", false)]
    [TestCase("[contoso]\\Project Collection Administrators Extra", false)]
    [TestCase("Project Collection Administrators", false)]
    [TestCase(null, false)]
    public void IsOrganizationAdministratorsGroup_MatchesTheEndOfThePrincipalNameExactly(string? principalName, bool expected)
    {
        TestData.Group(principalName).IsOrganizationAdministratorsGroup.Should().Be(expected);
    }
}