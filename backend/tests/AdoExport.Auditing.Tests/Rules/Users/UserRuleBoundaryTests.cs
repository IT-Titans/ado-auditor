using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Users;
using AdoExport.Auditing.Rules.Users.Reasons;

namespace AdoExport.Auditing.Tests.Rules.Users;

/// <summary>
/// Boundary and missing-data cases of the user rules that the happy-path tests next to this file do not reach.
/// </summary>
[TestFixture]
public class UserRuleBoundaryTests
{
    // UserTypeAuditRule

    [TestCase("MEMBER")]
    [TestCase("Member")]
    public void UserType_MetaTypeIsMatchedCaseInsensitively_Member(string metaType)
    {
        var result = new UserTypeAuditRule(EmptyData()).Audit(TestData.User(metaType: metaType));

        result.AssertRuleResult<UserIsOfTypeMemberReason>(Categories.Users, Severities.Ok);
    }

    [TestCase("GUEST")]
    [TestCase("Guest")]
    public void UserType_MetaTypeIsMatchedCaseInsensitively_Guest(string metaType)
    {
        var result = new UserTypeAuditRule(EmptyData()).Audit(TestData.User(metaType: metaType));

        result.AssertRuleResult<UserIsOfTypeGuestReason>(Categories.Users, Severities.Warning);
    }

    [TestCase("BUILD")]
    [TestCase("Build")]
    public void UserType_BuildDomainIsMatchedCaseInsensitively(string domain)
    {
        var result = new UserTypeAuditRule(EmptyData()).Audit(TestData.User(metaType: null, domain: domain));

        result.AssertRuleResult<UserIsOfTypeBuildAgentReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void UserType_AgentPoolDomainWithoutMetaType_IsAgentPool()
    {
        var result = new UserTypeAuditRule(EmptyData()).Audit(TestData.User(metaType: null, domain: "AgentPool"));

        result.AssertRuleResult<UserIsOfTypeAgentPoolReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void UserType_BuildDomainWithMemberMetaType_IsAMemberNotABuildAgent()
    {
        var result = new UserTypeAuditRule(EmptyData()).Audit(TestData.User(metaType: "member", domain: "build"));

        result.AssertRuleResult<UserIsOfTypeMemberReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void UserType_GuestMetaTypeWinsOverBuildDomain()
    {
        var result = new UserTypeAuditRule(EmptyData()).Audit(TestData.User(metaType: "guest", domain: "build"));

        result.AssertRuleResult<UserIsOfTypeGuestReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void UserType_WithoutMetaTypeAndWithoutDomain_IsUnknownAndCritical()
    {
        var result = new UserTypeAuditRule(EmptyData()).Audit(TestData.User(metaType: null, domain: null));

        result.AssertRuleResult<UserIsOfTypeUnknownReason>(Categories.Users, Severities.Critical);
    }

    [Test]
    public void UserType_WithoutMetaTypeAndWithForeignDomain_IsUnknownAndCritical()
    {
        var result = new UserTypeAuditRule(EmptyData()).Audit(TestData.User(metaType: null, domain: "contoso"));

        result.AssertRuleResult<UserIsOfTypeUnknownReason>(Categories.Users, Severities.Critical);
    }

    [Test]
    public void UserType_WithUnrecognisedMetaType_IsUnknownAndCritical()
    {
        var result = new UserTypeAuditRule(EmptyData()).Audit(TestData.User(metaType: "service", domain: "build"));

        result.AssertRuleResult<UserIsOfTypeUnknownReason>(Categories.Users, Severities.Critical);
    }

    // UserPatsAuditRule

    [Test]
    public void UserPats_DescriptorsAreComparedCaseInsensitively()
    {
        var owner = TestData.User("aad.ABC");
        var tokenOwner = TestData.User("AAD.abc");
        var tokens = Enumerable.Range(0, 4)
            .Select(_ => TestData.Token(owner: tokenOwner))
            .ToArray();

        var result = new UserPatsAuditRule(EmptyData(tokens)).Audit(owner);

        result.AssertRuleResult<UserExceedsOverallPatLimitReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void UserPats_TokensOfOtherUsersAreNotCounted()
    {
        var owner = TestData.User("owner");
        var tokens = Enumerable.Range(0, 10)
            .Select(i => TestData.Token(owner: TestData.User($"other-{i}")))
            .ToArray();

        var result = new UserPatsAuditRule(EmptyData(tokens)).Audit(owner);

        result.AssertRuleResult<UserIsWithinOverallPatLimitReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void UserPats_SshKeysDoNotCountTowardsThePatLimit()
    {
        var owner = TestData.User("owner");
        var keys = Enumerable.Range(0, 10)
            .Select(_ => TestData.Token(AccessTokenKind.SshKey, owner))
            .ToArray();

        var result = new UserPatsAuditRule(EmptyData(keys)).Audit(owner);

        result.AssertRuleResult<UserIsWithinOverallPatLimitReason>(Categories.Users, Severities.Ok);
    }

    // UserOrganizationAdminAuditRule

    [TestCase("[contoso]\\Project Collection Administrators")]
    [TestCase("vstfs:///Framework/IdentityDomain/abc\\Project Collection Administrators")]
    public void UserAdmin_AnyCollectionAdministratorsGroupMembershipMakesTheUserAdmin(string principalName)
    {
        var result = AuditAdmin(TestData.Group(principalName));

        result.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [TestCase("[contoso]\\Project Collection Administrators Extra")]
    [TestCase("[contoso]\\Project Collection Service Accounts")]
    [TestCase("[contoso]\\Contributors")]
    [TestCase("Project Collection Administrators")]
    public void UserAdmin_OtherGroupsDoNotMakeTheUserAdmin(string principalName)
    {
        var result = AuditAdmin(TestData.Group(principalName));

        result.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void UserAdmin_OneAdministratorGroupAmongSeveralGroupsIsEnough()
    {
        var result = AuditAdmin(
            TestData.Group("[contoso]\\Contributors"),
            TestData.Group("[contoso]\\Project Collection Administrators"),
            TestData.Group("[contoso]\\Readers"));

        result.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void UserAdmin_AGroupWithoutPrincipalNameDoesNotMakeTheUserAdminAndDoesNotFail()
    {
        var result = AuditAdmin(TestData.Group(null), TestData.Group("[contoso]\\Readers"));

        result.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void UserAdmin_AnotherUsersAdminMembershipDoesNotMakeTheAuditeeAdmin()
    {
        var auditee = TestData.User("auditee");
        var data = TestData.Snapshot(
            memberships: new()
            {
                ["admin"] = [TestData.Group("[contoso]\\Project Collection Administrators")],
                ["auditee"] = [],
            });

        var result = new UserOrganizationAdminAuditRule(data).Audit(auditee);

        result.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void UserAdmin_WhenUserHasNoMembershipEntry_IsNotAdmin()
    {
        var auditee = TestData.User("auditee");

        var result = new UserOrganizationAdminAuditRule(EmptyData()).Audit(auditee);

        result.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void UserAdmin_WithoutAnyEntitlements_IsNotAdmin()
    {
        var result = new UserOrganizationAdminAuditRule(EmptyData()).Audit(TestData.User("auditee"));

        result.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    private static AdoExport.Auditing.Rules.RuleResult AuditAdmin(params OrganizationGroup[] groups)
    {
        var auditee = TestData.User("auditee");
        var data = TestData.Snapshot(memberships: new() { ["auditee"] = groups });

        return new UserOrganizationAdminAuditRule(data).Audit(auditee);
    }

    private static OrganizationSnapshot EmptyData(AccessToken[]? tokens = null)
    {
        return TestData.Snapshot(tokens: tokens);
    }
}