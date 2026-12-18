namespace AdoExport.Auditing.Model;

/// <summary>
/// A group a user is a member of.
/// </summary>
public sealed class OrganizationGroup
{
    /// <summary>
    /// Suffix of the principal name of the group that makes its members administrators of the organization.
    /// </summary>
    public const string OrganizationAdministratorsPrincipalNameSuffix = "\\Project Collection Administrators";

    /// <summary>
    /// Gets the principal name of the group, which for groups of the organization ends in the name of the group.
    /// Missing when Azure DevOps did not send one.
    /// </summary>
    public string? PrincipalName { get; init; }

    /// <summary>
    /// Gets a value indicating whether this is the group whose members administer the organization.
    /// </summary>
    public bool IsOrganizationAdministratorsGroup =>
        PrincipalName?.EndsWith(OrganizationAdministratorsPrincipalNameSuffix, StringComparison.Ordinal) == true;
}