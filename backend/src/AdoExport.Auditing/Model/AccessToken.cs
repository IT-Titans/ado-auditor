namespace AdoExport.Auditing.Model;

/// <summary>
/// A personal access token or an SSH key of a user. Azure DevOps answers both with the same data and tells them
/// apart by a flag, so they are one type with a <see cref="Kind" />.
/// </summary>
/// <remarks>
/// The secret itself is not part of it. Instances are compared by reference, because the audit tells its subjects
/// apart that way.
/// </remarks>
public sealed class AccessToken
{
    /// <summary>
    /// Gets whether this is a personal access token or an SSH key.
    /// </summary>
    public required AccessTokenKind Kind { get; init; }

    /// <summary>
    /// Gets the user the token was listed for.
    /// </summary>
    public required OrganizationUser Owner { get; init; }

    /// <summary>
    /// Gets the id that identifies the token. Never empty.
    /// </summary>
    public required string AuthorizationId { get; init; }

    /// <summary>
    /// Gets the id of the user the token belongs to, as Azure DevOps names it on the token. It matches the origin id
    /// of the user and is what the token is looked up by. Missing when Azure DevOps did not send one.
    /// </summary>
    public string? UserId { get; init; }

    /// <summary>
    /// Gets the name the owner gave the token. Missing when Azure DevOps did not send one.
    /// </summary>
    public string? DisplayName { get; init; }

    /// <summary>
    /// Gets the instant from which the token is valid.
    /// </summary>
    public required DateTimeOffset ValidFrom { get; init; }

    /// <summary>
    /// Gets the instant until which the token is valid.
    /// </summary>
    public required DateTimeOffset ValidTo { get; init; }

    /// <summary>
    /// Gets the scopes the token grants, separated by blanks, or <c>app_token</c> for a token with the full scope.
    /// </summary>
    public required string Scope { get; init; }

    /// <summary>
    /// Gets the number of organizations the token is valid for. A token that names none is valid for all of them.
    /// Missing in the answer counts as none.
    /// </summary>
    public int TargetAccountCount { get; init; }
}