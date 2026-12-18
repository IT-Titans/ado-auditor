using FluentResults;

namespace AdoExport.Api.Services.Notifications;

/// <summary>
/// Takes a mail that nobody waits for and sends it later.
/// </summary>
public interface IMailQueue
{
    /// <summary>
    /// Queues <paramref name="send" /> to be run in the background, without waiting for it.
    /// </summary>
    /// <param name="kind">Names the mail in the log and in the counters.</param>
    /// <param name="send">Starts the send. Taken as a delegate so that an exception thrown
    /// while starting it is caught by the queue and not by the caller.</param>
    /// <returns><c>true</c> when the mail is queued. <c>false</c> when the queue is full or
    /// the service is stopping; the mail is then dropped, logged and counted. A caller does
    /// not have to act on it.</returns>
    bool TryEnqueue(MailKind kind, Func<Task<Result>> send);
}