using FluentValidation;

using JetBrains.Annotations;

namespace AdoExport.Api.Configuration;

[UsedImplicitly(Reason = "Registered to the DI automatically")]
public class TelemetryConfigurationValidator : AbstractValidator<TelemetryConfiguration>
{
    public TelemetryConfigurationValidator()
    {
        // The binder accepts a number for an enum, so a value that names no exporter
        // arrives here instead of failing earlier.
        RuleFor(x => x.Exporter).IsInEnum();
    }
}