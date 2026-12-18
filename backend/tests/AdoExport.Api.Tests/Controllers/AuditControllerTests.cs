using System.Net;
using System.Net.Http.Json;

using AdoExport.Api.Tests.Controllers.Support;
using AdoExport.Api.Tests.Telemetry;

namespace AdoExport.Api.Tests.Controllers;

public class AuditControllerTests : ControllerTestBase
{
    private static object ValidRequest(
        string organization = ControllerApiFactory.OrganizationOk,
        string email = "someone@example.com",
        bool? acceptedDataPolicy = true,
        bool? acceptedAnonymousAuditLogging = false) => new
        {
            organization,
            pat = "a-personal-access-token",
            email,
            acceptedDataPolicy,
            acceptedAnonymousAuditLogging,
        };

    // --- POST /api/audit ---

    [Test]
    public async Task StartAudit_WithValidRequest_ReturnsTheAuditId()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(acceptedAnonymousAuditLogging: true));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var auditId = await response.Content.ReadFromJsonAsync<Guid>();
        auditId.Should().NotBeEmpty();

        await Factory.FlushMailQueueAsync();

        // A finished audit reports its timings, and the organization because consent was given.
        Factory.Mail.Mails
            .Should()
            .ContainSingle(mail => mail.Body.Contains(auditId.ToString()))
            .Which.Body.Should().Contain("organizationName").And.Contain("apisInUseFor");
    }

    [Test]
    public async Task StartAudit_WithoutConsentToAnonymousLogging_KeepsTheOrganizationOutOfTheMetricsMail()
    {
        using var client = Factory.CreateUniqueClient();
        var organization = $"unlisted-org-{Guid.NewGuid():N}";

        // Any organization other than the known failures ends in a failed audit, but the
        // metrics mail is sent either way, so it is what is observed here.
        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(organization, acceptedAnonymousAuditLogging: false));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        await Factory.FlushMailQueueAsync();

        Factory.Mail.Mails
            .Where(mail => mail.Body.Contains(organization, StringComparison.Ordinal))
            .Should()
            .BeEmpty("the organization name may only be logged with explicit consent");
    }

    [Test]
    public async Task StartAudit_WithConsentToAnonymousLogging_PutsTheOrganizationIntoTheMetricsMail()
    {
        using var client = Factory.CreateUniqueClient();
        var organization = $"unlisted-org-{Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(organization, acceptedAnonymousAuditLogging: true));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        await Factory.FlushMailQueueAsync();

        Factory.Mail.Mails
            .Should()
            .ContainSingle(mail => mail.Body.Contains(organization, StringComparison.Ordinal))
            .Which.Subject.Should().Contain("Audit metrics");
    }

    [Test]
    public async Task StartAudit_WithoutAcceptedDataPolicy_ReturnsBadRequest()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(acceptedDataPolicy: false));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Consent for privacy policy is required");
    }

    [Test]
    public async Task StartAudit_WithNullDataPolicy_ReturnsBadRequest()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(acceptedDataPolicy: null));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task StartAudit_WithBlankOrganization_ReturnsBadRequest(string organization)
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(organization));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestCase("a/b")]
    [TestCase("a b")]
    [TestCase("-a")]
    [TestCase("a-")]
    [TestCase("contosä")]
    [TestCase("contoso\u0663")]
    [TestCase("contoso\n")]
    [TestCase("a?b#c")]
    [TestCase("..")]
    public async Task StartAudit_WithAnOrganizationNameAzureDevOpsDoesNotAllow_ReturnsBadRequestAndStartsNoAudit(string organization)
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(organization));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("letters A-Z, digits and hyphens");
    }

    [Test]
    public async Task StartAudit_WithAnOrganizationNameOf50Characters_ReturnsBadRequest()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(new string('a', 50)));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task StartAudit_WithAnOrganizationNameOf49Characters_IsNotRejectedAsInvalid()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(new string('a', 49)));

        response.StatusCode.Should().NotBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task StartAudit_WithoutAnOrganization_ReturnsBadRequest()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", new { pat = "a-pat", email = "someone@example.com", acceptedDataPolicy = true, acceptedAnonymousAuditLogging = false });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task StartAudit_WithAHyphenatedOrganizationName_IsPassedOnToTheAudit()
    {
        using var client = Factory.CreateUniqueClient();

        // The stand-in audit service fails every organization except the named ones, so the
        // answer shows that the request got past the validation and reached the audit.
        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest("contoso-dev", acceptedAnonymousAuditLogging: true));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        await Factory.FlushMailQueueAsync();

        Factory.Mail.Mails.Should().ContainSingle(mail => mail.Body.Contains("contoso-dev", StringComparison.Ordinal));
    }

    [Test]
    public async Task StartAudit_WithInvalidEmail_ReturnsBadRequest()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(email: "not-an-email"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task StartAudit_WhenConsentCannotBeStored_ReturnsServerErrorAndDoesNotStartTheAudit()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(email: ControllerApiFactory.EmailConsentFails));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        Factory.Mail.Mails.Should().NotContain(mail => mail.Body.Contains(ControllerApiFactory.EmailConsentFails));
    }

    [Test]
    public async Task StartAudit_WhenOrganizationIsNotFound_ReturnsUnauthorized()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(ControllerApiFactory.OrganizationNotFound));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Organization not found");
    }

    [Test]
    public async Task StartAudit_WhenPatLacksRights_ReturnsUnauthorized()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(ControllerApiFactory.OrganizationInsufficientRights));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("PAT scopes are invalid");
    }

    [Test]
    public async Task StartAudit_WhenPatIsInvalid_ReturnsUnauthorized()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(ControllerApiFactory.OrganizationInvalidPat));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("PAT is invalid");
    }

    [Test]
    public async Task StartAudit_WhenAzureDevOpsTimesOut_ReturnsGatewayTimeout()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(ControllerApiFactory.OrganizationTimedOut));

        response.StatusCode.Should().Be(HttpStatusCode.GatewayTimeout);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Azure DevOps did not answer in time");
    }

    [Test]
    public async Task StartAudit_WhenAnAnswerOfAzureDevOpsIsIncomplete_ReturnsBadGatewayThatNamesTheMember()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(ControllerApiFactory.OrganizationIncompleteAnswer));

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        (await response.Content.ReadAsStringAsync()).Should().Contain("'token.validFrom' is missing or invalid");
    }

    [Test]
    public async Task StartAudit_WhenAzureDevOpsKeepsThrottling_ReturnsServiceUnavailableWithTheWaitRoundedUp()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(ControllerApiFactory.OrganizationThrottled));

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(42));
        (await response.Content.ReadAsStringAsync()).Should().Contain("try again later");
    }

    [Test]
    public async Task StartAudit_WhenAzureDevOpsThrottlesWithoutSayingForHowLong_OffersAMinute()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(ControllerApiFactory.OrganizationThrottledWithoutHint));

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task StartAudit_WhenAuditFailsUnexpectedly_ReturnsServerError()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/audit", ValidRequest(ControllerApiFactory.OrganizationUnexpectedFailure));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
    }

    // The model attributes ([Required] and the length limits) answer for blank values.
    // [ApiController] turns a failed model into a 400 with a problem document before the
    // action runs, which is why the action carries no blank checks of its own.
    [TestCase("organization", "")]
    [TestCase("organization", "   ")]
    [TestCase("pat", "")]
    [TestCase("pat", " ")]
    [TestCase("pat", "\t")]
    [TestCase("pat", "\u00A0")]
    [TestCase("email", "")]
    [TestCase("email", "   ")]
    [TestCase("email", "\n")]
    [TestCase("organization", null)]
    [TestCase("pat", null)]
    [TestCase("email", null)]
    public async Task StartAudit_WithABlankField_IsRejectedByTheModelBeforeTheActionRuns(string field, string? value)
    {
        using var client = Factory.CreateUniqueClient();
        var request = new Dictionary<string, object?>
        {
            ["organization"] = ControllerApiFactory.OrganizationOk,
            ["pat"] = "a-personal-access-token",
            ["email"] = "someone@example.com",
            ["acceptedDataPolicy"] = true,
            ["acceptedAnonymousAuditLogging"] = false,
        };
        request[field] = value;

        var response = await client.PostAsJsonAsync("/api/audit", request);

        await AssertRejectedByTheModelAsync(response, field);
    }

    [TestCase("organization")]
    [TestCase("pat")]
    [TestCase("email")]
    public async Task StartAudit_WithAMissingField_IsRejectedByTheModelBeforeTheActionRuns(string field)
    {
        using var client = Factory.CreateUniqueClient();
        var request = new Dictionary<string, object?>
        {
            ["organization"] = ControllerApiFactory.OrganizationOk,
            ["pat"] = "a-personal-access-token",
            ["email"] = "someone@example.com",
            ["acceptedDataPolicy"] = true,
            ["acceptedAnonymousAuditLogging"] = false,
        };
        request.Remove(field);

        var response = await client.PostAsJsonAsync("/api/audit", request);

        await AssertRejectedByTheModelAsync(response, field, missing: true);
    }

    private static async Task AssertRejectedByTheModelAsync(HttpResponseMessage response, string field, bool missing = false)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        // The answer of the action itself would be a plain sentence such as "PAT is
        // required" without this structure.
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        if (missing)
        {
            errors.GetProperty("$").EnumerateArray()
                .Select(error => error.GetString())
                .Should().ContainSingle().Which.Should().Contain($"missing required properties including: '{field}'");
            return;
        }

        var property = char.ToUpperInvariant(field[0]) + field[1..];
        errors.GetProperty(property).EnumerateArray()
            .Select(error => error.GetString())
            .Should().Contain(message => message!.EndsWith("is required.", StringComparison.Ordinal));
    }

    // --- GET /api/audit/{auditId} ---

    [Test]
    public async Task GetAuditSummary_ForCachedAudit_ReturnsTheSummary()
    {
        var auditId = await Factory.SeedAuditAsync();
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/audit/{auditId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await ReadJsonAsync(response);
        json.GetProperty("criticalCount").GetInt32().Should().BeGreaterThan(0);
        json.GetProperty("summaries").GetArrayLength().Should().BeGreaterThan(0);
    }

    [Test]
    public async Task GetAuditSummary_ForExpiredAudit_ReturnsGone()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/audit/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Gone);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Audit not found or expired");
    }

    [Test]
    public async Task GetAuditSummary_WithEmptyAuditId_ReturnsBadRequest()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync($"/api/audit/{Guid.Empty}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Audit-Id is required");
    }

    [Test]
    public async Task GetAuditSummary_WithMalformedAuditId_IsNotRouted()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.GetAsync("/api/audit/not-a-guid");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}