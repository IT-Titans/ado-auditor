using AdoExport.Client.AdoApi.Errors;

using FluentResults;

namespace AdoExport.Client.Tests.AdoApi.Errors;

public class ErrorTypesTests
{
    [Test]
    public void InvalidPatError_constructors_carry_message_and_cause()
    {
        var cause = new Error("inner");

        new InvalidPatError().Message.Should().BeNull();
        new InvalidPatError("m").Message.Should().Be("m");
        new InvalidPatError("m", cause).Reasons.Should().Contain(cause);
    }

    [Test]
    public void InsufficientRightsError_constructors_carry_message_and_cause()
    {
        var cause = new Error("inner");

        new InsufficientRightsError().Message.Should().BeNull();
        new InsufficientRightsError("m").Message.Should().Be("m");
        new InsufficientRightsError("m", cause).Reasons.Should().Contain(cause);
    }

    [Test]
    public void OrganizationNotFoundError_constructors_carry_message_and_cause()
    {
        var cause = new Error("inner");

        new OrganizationNotFoundError().Message.Should().BeNull();
        new OrganizationNotFoundError("m").Message.Should().Be("m");
        new OrganizationNotFoundError("m", cause).Reasons.Should().Contain(cause);
    }

    [Test]
    public void AdoRequestTimedOutError_constructors_carry_message_and_cause()
    {
        var cause = new Error("inner");

        new AdoRequestTimedOutError().Message.Should().BeNull();
        new AdoRequestTimedOutError("m").Message.Should().Be("m");
        new AdoRequestTimedOutError("m", cause).Reasons.Should().Contain(cause);
    }

    [Test]
    public void AdoThrottledError_carries_the_wait_message_and_cause()
    {
        var cause = new Error("inner");

        var named = new AdoThrottledError(TimeSpan.FromSeconds(3), "m");
        named.RetryAfter.Should().Be(TimeSpan.FromSeconds(3));
        named.Message.Should().Be("m");

        var unnamed = new AdoThrottledError(null, "m", cause);
        unnamed.RetryAfter.Should().BeNull();
        unnamed.Reasons.Should().Contain(cause);
    }
}
