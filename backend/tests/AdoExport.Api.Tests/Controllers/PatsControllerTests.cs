using System.Net;

using AdoExport.Api.Tests.Controllers.Support;

namespace AdoExport.Api.Tests.Controllers;

public class PatsControllerTests : ControllerTestBase
{
    [Test]
    public async Task GetAllPats_ReturnsEveryPatOfTheAudit()
    {
        var auditId = await Factory.SeedAuditAsync();
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/pats?auditId={auditId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await ReadJsonAsync(response);
        json.GetProperty("organizationName").GetString().Should().Be(TestAuditData.OrganizationName);
        json.GetProperty("validUntil").GetString().Should().StartWith("2026-11-12");

        var pats = json.GetProperty("pats").EnumerateArray().ToArray();
        pats.Select(pat => pat.GetProperty("id").GetString())
            .Should()
            .Equal(TestAuditData.FirstPatId, TestAuditData.SecondPatId);

        var first = pats[0];
        first.GetProperty("user").GetProperty("userName").GetString().Should().Be("Alice");
        first.GetProperty("scopes").EnumerateArray().Select(scope => scope.GetString())
            .Should()
            .Equal("vso.code", "vso.build");
        first.GetProperty("affectedPatRulesCounts").GetProperty("totalCriticals").GetInt32().Should().Be(1);
        first.GetProperty("affectedPatRulesCounts").GetProperty("totalWarnings").GetInt32().Should().Be(1);
    }

    [Test]
    public async Task GetAllPats_ListsATokenWhoseOwnerCannotBeFoundWithANullUser()
    {
        var auditId = await Factory.SeedAuditAsync(TestAuditData.Create(firstPatOwnerUnresolvable: true));
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/pats?auditId={auditId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var pats = (await ReadJsonAsync(response)).GetProperty("pats").EnumerateArray().ToDictionary(pat => pat.GetProperty("id").GetString()!);
        pats.Keys.Should().BeEquivalentTo(TestAuditData.FirstPatId, TestAuditData.SecondPatId);
        pats[TestAuditData.FirstPatId].GetProperty("user").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        pats[TestAuditData.SecondPatId].GetProperty("user").GetProperty("userName").GetString().Should().Be("Bob");
    }

    [Test]
    public async Task GetAllPats_WithoutAuditId_ReturnsBadRequest()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync("/api/pats");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Audit-Id is required");
    }

    [Test]
    public async Task GetAllPats_ForExpiredAudit_ReturnsGone()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/pats?auditId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Gone);
    }

    [Test]
    public async Task GetPatById_ReturnsThePatWithItsRulesMostSevereFirst()
    {
        var auditId = await Factory.SeedAuditAsync();
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/pats/{TestAuditData.FirstPatId}?auditId={auditId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await ReadJsonAsync(response);
        json.GetProperty("pat").GetProperty("id").GetString().Should().Be(TestAuditData.FirstPatId);

        var rules = json.GetProperty("rules").EnumerateArray().ToArray();
        rules.Select(rule => rule.GetProperty("id").GetGuid())
            .Should()
            .Equal(TestAuditData.PatAppScopeRuleId, TestAuditData.PatExpiresOverQuarterRuleId);

        // The count is across the whole audit, not just this PAT: both PATs have the app scope.
        rules[0].GetProperty("totalCounts").GetInt32().Should().Be(2);
        rules[1].GetProperty("totalCounts").GetInt32().Should().Be(1);
    }

    [Test]
    public async Task GetPatById_ForUnknownPat_ReturnsNotFound()
    {
        var auditId = await Factory.SeedAuditAsync();
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/pats/does-not-exist?auditId={auditId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("PAT not found");
    }

    [Test]
    public async Task GetPatById_WithoutAuditId_ReturnsBadRequest()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/pats/{TestAuditData.FirstPatId}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task GetPatById_ForExpiredAudit_ReturnsGone()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/pats/{TestAuditData.FirstPatId}?auditId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Gone);
    }

    // Model binding rejects a blank route value before the action runs, which is why the
    // action has no blank check of its own: the answer is a problem document, not a sentence.
    [Test]
    public async Task GetPatById_WithBlankPatId_IsRejectedByModelBinding()
    {
        var auditId = await Factory.SeedAuditAsync();
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/pats/%20?auditId={auditId}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        (await ReadJsonAsync(response)).GetProperty("errors").GetProperty("patId").GetArrayLength().Should().BeGreaterThan(0);
    }
}
