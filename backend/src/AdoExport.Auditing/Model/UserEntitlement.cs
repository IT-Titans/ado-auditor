namespace AdoExport.Auditing.Model;

/// <summary>
/// What an organization has assigned to one of its users.
/// </summary>
public sealed class UserEntitlement
{
    /// <summary>
    /// Gets the descriptor of the user the entitlement belongs to. Never empty.
    /// </summary>
    public required string UserDescriptor { get; init; }

    /// <summary>
    /// Gets the access level of the user. Missing when Azure DevOps did not send one; the user then has no access
    /// level in the audit.
    /// </summary>
    public AccessLevel? AccessLevel { get; init; }
}