using AdoExport.Auditing.Model;

namespace AdoExport.Api.Auditing;

public static class OrganizationUserExtensions
{
    /// <summary>
    /// Gets the meta type of the <paramref name="user" /> as the API returns it: the meta type Azure DevOps reported,
    /// or <c>unknown</c> for a user it reported none for.
    /// </summary>
    public static string DisplayableMetaType(this OrganizationUser user)
    {
        Guard.IsNotNull(user);

        return user.MetaType ?? "unknown";
    }
}