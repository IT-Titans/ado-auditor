using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace AdoExport.Api.Controllers.Models;

/// <summary>
/// Accepts the names Azure DevOps allows for an organization. A missing value is left to
/// <see cref="RequiredAttribute" />.
/// </summary>
/// <remarks>
/// Source: https://learn.microsoft.com/en-us/azure/devops/organizations/settings/naming-restrictions
/// (section "Organization names", read on 18.12.2026): only letters of the English alphabet, start and end with a
/// letter or number, letters, numbers or hyphens in between, under 50 characters.
/// The characters are spelled out because <c>\d</c> and <c>\w</c> also match non-ASCII characters in .NET.
/// <c>\z</c> instead of <c>$</c> because <c>$</c> also matches before a trailing line feed. The frontend form
/// uses the same pattern, with <c>$</c>, which only matches at the very end in JavaScript.
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed partial class OrganizationNameAttribute : ValidationAttribute
{
    public const int MaxLength = 49;

    public const string Pattern = @"^[A-Za-z0-9](?:[A-Za-z0-9-]{0,47}[A-Za-z0-9])?\z";

    public const string DefaultErrorMessage =
        "Organization name may only contain the letters A-Z, digits and hyphens, must start and end with a letter or digit, and can have up to 49 characters.";

    public OrganizationNameAttribute()
        : base(DefaultErrorMessage)
    {
    }

    public static bool IsValidName(string? name) => name is not null && OrganizationNameRegex().IsMatch(name);

    public override bool IsValid(object? value) => value is null || (value is string name && IsValidName(name));

    [GeneratedRegex(Pattern, RegexOptions.CultureInvariant)]
    private static partial Regex OrganizationNameRegex();
}
