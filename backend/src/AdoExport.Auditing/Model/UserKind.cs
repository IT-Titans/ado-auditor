namespace AdoExport.Auditing.Model;

/// <summary>
/// What kind of identity an <see cref="OrganizationUser" /> is.
/// </summary>
public enum UserKind
{
    /// <summary>
    /// A kind that is none of the others, or that Azure DevOps did not name and that has no known domain either.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// A member of the organization.
    /// </summary>
    Member,

    /// <summary>
    /// A guest of the organization.
    /// </summary>
    Guest,

    /// <summary>
    /// The identity of a build service. Azure DevOps names no kind for it; it is recognised by its domain.
    /// </summary>
    BuildIdentity,

    /// <summary>
    /// The identity of an agent pool. Azure DevOps names no kind for it; it is recognised by its domain.
    /// </summary>
    AgentPoolIdentity,
}