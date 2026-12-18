using FluentValidation;

using JetBrains.Annotations;

namespace AdoExport.Api.Configuration;

[UsedImplicitly(Reason = "Registered to the DI automatically")]
public class ErrorReportsMailConfigurationValidator : AbstractValidator<ErrorReportsMailConfiguration>
{
    public ErrorReportsMailConfigurationValidator()
    {
        // A switched-off mail needs no address.
        When(x => x.Enabled, () =>
        {
            RuleFor(x => x.Sender)
                .NotEmpty()
                .EmailAddress();

            RuleFor(x => x.Receiver)
                .NotEmpty()
                .EmailAddress();
        });
    }
}