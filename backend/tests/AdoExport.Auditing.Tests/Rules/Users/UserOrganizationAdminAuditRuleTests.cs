using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Users;
using AdoExport.Auditing.Rules.Users.Reasons;

namespace AdoExport.Auditing.Tests.Rules.Users;

[TestFixture]
public class UserOrganizationAdminAuditRuleTests
{
    [Test]
    public void Audit_WhenAuditeeIsNull_Throws()
    {
        var sut = new UserOrganizationAdminAuditRule(TestData.Snapshot());

        Assert.Throws<ArgumentNullException>(() => sut.Audit(null!));
    }

    [Test]
    public void Audit_WhenUserIsNotInAnyGroups_ReturnsUserIsNotOrganizationAdminReason()
    {
        var auditee = TestData.User("aad.alice");
        var snapshot = TestData.Snapshot(
            entitlements: [Entitlement(auditee)],
            memberships: new() { ["aad.alice"] = [] });

        var ruleResult = new UserOrganizationAdminAuditRule(snapshot).Audit(auditee);

        ruleResult.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void Audit_WhenUserIsNotInProjectCollectionAdminGroup_ReturnsUserIsNotOrganizationAdminReason()
    {
        var auditee = TestData.User("aad.alice");
        var snapshot = TestData.Snapshot(
            entitlements: [Entitlement(auditee)],
            memberships: new() { ["aad.alice"] = [TestData.Group("collection-id\\Contributors")] });

        var ruleResult = new UserOrganizationAdminAuditRule(snapshot).Audit(auditee);

        ruleResult.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void Audit_WhenUserIsInProjectCollectionAdminGroup_ReturnsUserIsOrganizationAdminReason()
    {
        var auditee = TestData.User("aad.alice");
        var snapshot = TestData.Snapshot(
            entitlements: [Entitlement(auditee)],
            memberships: new() { ["aad.alice"] = [TestData.Group("collection-id\\Project Collection Administrators")] });

        var ruleResult = new UserOrganizationAdminAuditRule(snapshot).Audit(auditee);

        ruleResult.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void Audit_WhenUserIsOnlyInTheAdministratorSet_ReturnsUserIsOrganizationAdminReason()
    {
        // Reached through a nested group: the direct memberships do not name the administrators group.
        var auditee = TestData.User("aad.nested");
        var snapshot = TestData.Snapshot(
            memberships: new() { ["aad.nested"] = [TestData.Group("[org]\\Ops")] },
            administrators: ["aad.nested"]);

        var ruleResult = new UserOrganizationAdminAuditRule(snapshot).Audit(auditee);

        ruleResult.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void Audit_WhenAdministratorHasNoEntitlementEntry_ReturnsUserIsOrganizationAdminReason()
    {
        var auditee = TestData.User("aad.noentitlement");
        var snapshot = TestData.Snapshot(administrators: ["aad.noentitlement"]);

        var ruleResult = new UserOrganizationAdminAuditRule(snapshot).Audit(auditee);

        ruleResult.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void Audit_WhenDirectMemberHasNoEntitlementEntry_ReturnsUserIsOrganizationAdminReason()
    {
        var auditee = TestData.User("aad.direct");
        var snapshot = TestData.Snapshot(
            memberships: new() { ["aad.direct"] = [TestData.Group("[org]\\Project Collection Administrators")] });

        var ruleResult = new UserOrganizationAdminAuditRule(snapshot).Audit(auditee);

        ruleResult.AssertRuleResult<UserIsOrganizationAdminReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void Audit_WhenAdministratorSetNamesOthersOnly_ReturnsUserIsNotOrganizationAdminReason()
    {
        var auditee = TestData.User("aad.plain");
        var snapshot = TestData.Snapshot(administrators: ["aad.someone-else"]);

        var ruleResult = new UserOrganizationAdminAuditRule(snapshot).Audit(auditee);

        ruleResult.AssertRuleResult<UserIsNotOrganizationAdminReason>(Categories.Users, Severities.Ok);
    }

    private static UserEntitlement Entitlement(OrganizationUser user)
    {
        return new UserEntitlement { UserDescriptor = user.Descriptor };
    }
}