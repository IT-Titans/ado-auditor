using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Pats.Reasons;
using AdoExport.Auditing.Rules.SshKeys.Reasons;
using AdoExport.Auditing.Rules.Users.Reasons;
using AdoExport.Common.Services;

namespace AdoExport.Auditing.Tests;

[TestFixture]
public class AuditorTests
{
    private static readonly DateTime StartedAt = new(2026, 11, 12, 8, 0, 0, DateTimeKind.Utc);

    private static readonly DateTime FinishedAt = new(2026, 11, 12, 8, 0, 5, DateTimeKind.Utc);

    [Test]
    public void Constructor_WhenDateTimeServiceIsNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => _ = new Auditor(null!));
    }

    [Test]
    public void AuditOrganizationAsync_WhenCreateAuditDataIsNull_Throws()
    {
        var sut = CreateSut();

        Assert.ThrowsAsync<ArgumentNullException>(() => sut.AuditOrganizationAsync(null!));
    }

    [Test]
    public async Task AuditOrganizationAsync_WithEmptyData_ReturnsSuccessfulAuditWithoutFindings()
    {
        var sut = CreateSut();
        var data = CreateAuditData(CreateSnapshot());

        var result = await sut.AuditOrganizationAsync(data);

        result.IsSuccess.Should().BeTrue();
        result.Value.PatAuditResults.Should().BeEmpty();
        result.Value.SshKeysAuditResults.Should().BeEmpty();
        result.Value.UserAuditResults.Should().BeEmpty();
    }

    [Test]
    public async Task AuditOrganizationAsync_CarriesMetadataIntoTheAudit()
    {
        var sut = CreateSut();
        var data = CreateAuditData(CreateSnapshot());

        var result = await sut.AuditOrganizationAsync(data);

        result.Value.Metadata.Should().BeSameAs(data.Metadata);
        result.Value.AuditId.Should().Be(data.Metadata.AuditId);
        result.Value.OrganizationName.Should().Be("contoso");
    }

    [Test]
    public async Task AuditOrganizationAsync_RecordsStartAndFinishOfTheCalculation()
    {
        var sut = CreateSut();
        var data = CreateAuditData(CreateSnapshot());

        await sut.AuditOrganizationAsync(data);

        data.Metadata.StartCalculatingAuditAt.Should().Be(StartedAt);
        data.Metadata.FinishCalculatingAuditAt.Should().Be(FinishedAt);
    }

    [Test]
    public async Task AuditOrganizationAsync_AuditsEveryPrivateTokenAsPatWithAllThreePatRules()
    {
        var sut = CreateSut();
        var data = CreateAuditData(CreateSnapshot(
            tokens:
            [
                TestData.Token(365, scope: "app_token", targetAccounts: 0),
                TestData.Token(30, scope: "vso.code", targetAccounts: 1),
            ]));

        var result = await sut.AuditOrganizationAsync(data);

        var pats = result.Value.PatAuditResults;
        pats.Should().HaveCount(2);
        pats[0].RuleResults.Select(r => r.Reason.GetType()).Should().Equal(
            typeof(PatExpiresInOverHalfAYearReason),
            typeof(PatHasAppScopeReason),
            typeof(PatIsValidForAllOrganizationsReason));
        pats[1].RuleResults.Select(r => r.Reason.GetType()).Should().Equal(
            typeof(PatExpiresWithinShortTimeRangeReason),
            typeof(PatHasLimitedScopeReason),
            typeof(PatIsValidForOnlyOneOrganizationReason));
        pats.GetTotalRuleResultsBySeverity(Severities.Critical).Should().Be(3);
    }

    [Test]
    public async Task AuditOrganizationAsync_AuditsEveryPublicTokenAsSshKeyWithBothSshKeyRules()
    {
        var sut = CreateSut();
        var data = CreateAuditData(CreateSnapshot(
            tokens: [TestData.Token(400, AccessTokenKind.SshKey, targetAccounts: 2)]));

        var result = await sut.AuditOrganizationAsync(data);

        var keys = result.Value.SshKeysAuditResults;
        keys.Should().ContainSingle();
        keys[0].RuleResults.Select(r => r.Reason.GetType()).Should().Equal(
            typeof(SshKeyExpiresInOverAYearReason),
            typeof(SshKeyIsValidForMoreThanOneOrganizationReason));
    }

    [Test]
    public async Task AuditOrganizationAsync_KeepsPatsAndSshKeysApart()
    {
        var sut = CreateSut();
        var privateToken = TestData.Token(10);
        var publicToken = TestData.Token(10, AccessTokenKind.SshKey);
        var data = CreateAuditData(CreateSnapshot(tokens: [privateToken, publicToken]));

        var result = await sut.AuditOrganizationAsync(data);

        result.Value.PatAuditResults.Single().Auditee.Should().BeSameAs(privateToken);
        result.Value.SshKeysAuditResults.Single().Auditee.Should().BeSameAs(publicToken);
    }

    [Test]
    public async Task AuditOrganizationAsync_AuditsMembersAndGuestsButSkipsBuildAndAgentPoolIdentities()
    {
        var sut = CreateSut();
        var member = TestData.User("member");
        var guest = TestData.User("guest", metaType: "guest");
        var buildIdentity = TestData.User("build", metaType: null, domain: "build");
        var agentPool = TestData.User("pool", metaType: null, domain: "agentpool");
        var unknownMetaType = TestData.User("other", metaType: "service");
        var data = CreateAuditData(CreateSnapshot(users: [member, buildIdentity, guest, agentPool, unknownMetaType]));

        var result = await sut.AuditOrganizationAsync(data);

        result.Value.UserAuditResults.Select(r => r.Auditee).Should().Equal(member, guest);
    }

    [Test]
    public async Task AuditOrganizationAsync_AppliesTypePatLimitAndAdminRulesToEachUser()
    {
        var sut = CreateSut();
        var member = TestData.User("member");
        var guest = TestData.User("guest", metaType: "guest");
        var tokens = Enumerable.Range(0, 4)
            .Select(_ => TestData.Token(10, owner: member))
            .ToArray();
        var data = CreateAuditData(CreateSnapshot(
            users: [member, guest],
            tokens: tokens,
            memberships: new Dictionary<string, IReadOnlyList<OrganizationGroup>>
            {
                ["member"] = [TestData.Group("[contoso]\\Project Collection Administrators")],
            }));

        var result = await sut.AuditOrganizationAsync(data);

        var results = result.Value.UserAuditResults;
        results[0].RuleResults.Select(r => r.Reason.GetType()).Should().Equal(
            typeof(UserIsOfTypeMemberReason),
            typeof(UserExceedsOverallPatLimitReason),
            typeof(UserIsOrganizationAdminReason));
        results[1].RuleResults.Select(r => r.Reason.GetType()).Should().Equal(
            typeof(UserIsOfTypeGuestReason),
            typeof(UserIsWithinOverallPatLimitReason),
            typeof(UserIsNotOrganizationAdminReason));
    }

    [Test]
    public void AuditOrganizationAsync_WhenExportedDataIsMissing_ThrowsInsteadOfReportingAllClear()
    {
        var sut = CreateSut();
        var data = CreateAuditData(null);

        Assert.ThrowsAsync<ArgumentNullException>(() => sut.AuditOrganizationAsync(data));
    }

    private static Auditor CreateSut()
    {
        var dateTimeService = new Mock<IDateTimeService>();
        dateTimeService.SetupSequence(service => service.UtcNow())
            .Returns(StartedAt)
            .Returns(FinishedAt);

        return new Auditor(dateTimeService.Object);
    }

    private static CreateAuditData CreateAuditData(OrganizationSnapshot? snapshot)
    {
        return new CreateAuditData
        {
            Metadata = new AuditMetadata
            {
                AuditId = Guid.NewGuid(),
                OrganizationName = "contoso",
                ExpiresAfter = TimeSpan.FromHours(1),
            },
            ExportedData = snapshot,
        };
    }

    private static OrganizationSnapshot CreateSnapshot(
        OrganizationUser[]? users = null,
        AccessToken[]? tokens = null,
        Dictionary<string, IReadOnlyList<OrganizationGroup>>? memberships = null)
    {
        return TestData.Snapshot(users: users, tokens: tokens, memberships: memberships);
    }
}