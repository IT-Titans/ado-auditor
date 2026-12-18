namespace AdoExport.Client.AdoApi.Models;

public class SessionTokenWithUser
{
    public required SessionTokenDto SessionToken { get; init; }

    public required UserDto User { get; init; }
}