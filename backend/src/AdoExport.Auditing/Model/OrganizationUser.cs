namespace AdoExport.Auditing.Model;

/// <summary>
/// An identity of the audited organization: a member or guest, but also the identities of services such as
/// build agents.
/// </summary>
/// <remarks>
/// Instances are compared by reference, because the audit tells its subjects apart that way.
/// </remarks>
public sealed class OrganizationUser
{
    private const string MemberMetaType = "member";

    private const string GuestMetaType = "guest";

    private const string BuildDomain = "build";

    private const string AgentPoolDomain = "agentpool";

    /// <summary>
    /// Gets the subject descriptor, which identifies the user in every answer of Azure DevOps. Never empty.
    /// </summary>
    public required string Descriptor { get; init; }

    /// <summary>
    /// Gets the name to show for the user. Missing when Azure DevOps did not send one.
    /// </summary>
    public string? DisplayName { get; init; }

    /// <summary>
    /// Gets the meta type Azure DevOps reports for the user, for example <c>member</c> or <c>guest</c>, as it
    /// reports it. Missing for identities of services, which Azure DevOps sends without one.
    /// </summary>
    public string? MetaType { get; init; }

    /// <summary>
    /// Gets the domain of the user, for example <c>build</c> for the identity of a build service. It tells service
    /// identities apart when there is no <see cref="MetaType" />. Missing when Azure DevOps did not send one.
    /// </summary>
    public string? Domain { get; init; }

    /// <summary>
    /// Gets the kind of identity this user is.
    /// </summary>
    public UserKind Kind
    {
        get
        {
            if (string.Equals(MetaType, GuestMetaType, StringComparison.OrdinalIgnoreCase))
            {
                return UserKind.Guest;
            }

            if (MetaType is null && string.Equals(Domain, BuildDomain, StringComparison.OrdinalIgnoreCase))
            {
                return UserKind.BuildIdentity;
            }

            if (MetaType is null && string.Equals(Domain, AgentPoolDomain, StringComparison.OrdinalIgnoreCase))
            {
                return UserKind.AgentPoolIdentity;
            }

            if (string.Equals(MetaType, MemberMetaType, StringComparison.OrdinalIgnoreCase))
            {
                return UserKind.Member;
            }

            return UserKind.Unknown;
        }
    }

    /// <summary>
    /// Gets a value indicating whether the user is a person's identity (member or guest) and not the identity of
    /// a service. Only those own personal access tokens and SSH keys, and only those are audited as users.
    /// </summary>
    public bool IsRealUser => Kind is UserKind.Member or UserKind.Guest;
}