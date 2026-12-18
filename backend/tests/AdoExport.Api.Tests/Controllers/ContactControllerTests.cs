using System.Net;
using System.Net.Http.Json;

using AdoExport.Api.Tests.Controllers.Support;

namespace AdoExport.Api.Tests.Controllers;

public class ContactControllerTests : ControllerTestBase
{
    private static Dictionary<string, object?> ValidInquiry(string message) => new()
    {
        ["acceptedDataPolicy"] = true,
        ["name"] = "Someone",
        ["email"] = "someone@example.com",
        ["message"] = message,
    };

    private static string NewText() => $"inquiry-{Guid.NewGuid():N}";

    [Test]
    public async Task SubmitContactInquiry_WithValidInquiry_SendsTheContactMail()
    {
        using var client = Factory.CreateUniqueClient();
        var text = NewText();

        var response = await client.PostAsJsonAsync("/api/contact", ValidInquiry(text));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Factory.Mail.Mails.Should().ContainSingle(mail => mail.Body.Contains(text));
    }

    // [ApiController] rejects an invalid model with a 400 problem document before the
    // action runs, so the action does not check the model state itself.
    [Test]
    public async Task SubmitContactInquiry_WithInvalidEmail_IsRejectedByTheModelBeforeTheActionRuns()
    {
        using var client = Factory.CreateUniqueClient();
        var text = NewText();
        var inquiry = ValidInquiry(text);
        inquiry["email"] = "not-an-email";

        var response = await client.PostAsJsonAsync("/api/contact", inquiry);

        await AssertRejectedByTheModelAsync(response, "Email", "Email address is not valid.");
        Factory.Mail.Mails.Should().NotContain(mail => mail.Body.Contains(text));
    }

    [Test]
    public async Task SubmitContactInquiry_WithOverlongMessage_IsRejectedByTheModelBeforeTheActionRuns()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsJsonAsync("/api/contact", ValidInquiry(new string('x', 2001)));

        await AssertRejectedByTheModelAsync(response, "Message", "Message cannot exceed 2000 characters.");
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase(null)]
    public async Task SubmitContactInquiry_WithBlankMessage_IsRejectedByTheModelBeforeTheActionRuns(string? message)
    {
        using var client = Factory.CreateUniqueClient();
        var inquiry = ValidInquiry(NewText());
        inquiry["message"] = message;

        var response = await client.PostAsJsonAsync("/api/contact", inquiry);

        await AssertRejectedByTheModelAsync(response, "Message", "Message is required.");
    }

    [Test]
    public async Task SubmitContactInquiry_FromABotWithInvalidEmail_IsStillRejectedByTheModel()
    {
        // The model is checked before the bot field is looked at, as it was when the action
        // checked the model state itself.
        using var client = Factory.CreateUniqueClient();
        var inquiry = ValidInquiry(NewText());
        inquiry["email"] = "not-an-email";
        inquiry["company"] = "A bot Inc.";

        var response = await client.PostAsJsonAsync("/api/contact", inquiry);

        await AssertRejectedByTheModelAsync(response, "Email", "Email address is not valid.");
    }

    [Test]
    public async Task SubmitContactInquiry_WithoutABody_IsRejectedBeforeTheActionRuns()
    {
        using var client = Factory.CreateUniqueClient();

        var response = await client.PostAsync("/api/contact", new StringContent(string.Empty, System.Text.Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    private static async Task AssertRejectedByTheModelAsync(HttpResponseMessage response, string property, string message)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await ReadJsonAsync(response);
        problem.GetProperty("errors").GetProperty(property).EnumerateArray()
            .Select(error => error.GetString())
            .Should().Contain(message);
    }
}
