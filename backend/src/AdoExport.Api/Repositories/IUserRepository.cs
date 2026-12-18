using AdoExport.Auditing.Model;

namespace AdoExport.Api.Repositories;

public interface IUserRepository
{
    /// <summary>
    /// Gets the user that is associated to the given <paramref name="userId" />.<br />
    /// The <paramref name="userId" /> is a specific id that is tied to a <see cref="AccessToken" />; a token that has none is matched by a missing id.
    /// </summary>
    /// <param name="userId">The user id to get the associated user for.</param>
    /// <returns>The associated user if any; otherwise null.</returns>
    Task<OrganizationUser?> GetUserByUserIdAsync(string? userId);

    /// <summary>
    /// Gets all users from the organization.<br />
    /// This includes "real" users such as members and guests but "implicit" users such as build agents etc. as well.
    /// </summary>
    /// <returns>A list of all users.</returns>
    Task<IReadOnlyList<OrganizationUser>> GetAllUsersAsync();

    /// <summary>
    /// Gets the <see cref="AccessLevel" /> for the given <paramref name="userDescriptor" />.<br />
    /// Only users that have entitlements have an <see cref="AccessLevel" /> associated. 
    /// </summary>
    /// <param name="userDescriptor">The users descriptor used to identify.</param>
    Task<AccessLevel?> GetAccessLevelByUserDescriptorAsync(string userDescriptor);

    /// <summary>
    /// Gets the user that is identified by the given <paramref name="userDescriptor" />. 
    /// </summary>
    /// <param name="userDescriptor">The user descriptor.</param>
    Task<OrganizationUser?> GetUserByDescriptorAsync(string userDescriptor);
}