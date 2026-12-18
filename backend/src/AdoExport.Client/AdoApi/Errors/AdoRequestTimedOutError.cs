using FluentResults;

namespace AdoExport.Client.AdoApi.Errors;

/// <summary>
/// Azure DevOps did not answer within the time the HTTP client allows.
/// </summary>
public class AdoRequestTimedOutError : Error
{
    public AdoRequestTimedOutError()
    {
    }

    public AdoRequestTimedOutError(string message)
        : base(message)
    {
    }

    public AdoRequestTimedOutError(string message, IError causedBy)
        : base(message, causedBy)
    {
    }
}
