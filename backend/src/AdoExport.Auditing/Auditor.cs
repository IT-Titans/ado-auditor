using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Pats;
using AdoExport.Auditing.Rules.SshKeys;
using AdoExport.Auditing.Rules.Users;
using AdoExport.Common.Services;

using FluentResults;

namespace AdoExport.Auditing;

public class Auditor : IAuditor
{
    private readonly IDateTimeService _dateTimeService;

    public Auditor(IDateTimeService dateTimeService)
    {
        Guard.IsNotNull(dateTimeService);

        _dateTimeService = dateTimeService;
    }

    /// <inheritdoc />
    public Task<Result<Audit>> AuditOrganizationAsync(CreateAuditData createAuditData)
    {
        Guard.IsNotNull(createAuditData);

        createAuditData.Metadata.StartCalculatingAuditAt = _dateTimeService.UtcNow();

        var data = createAuditData.ExportedData!;

        var patAuditRules = new PersonalAccessTokenAuditRules(data);
        var patResults = data
            .Tokens
            .Where(token => token.Kind == AccessTokenKind.PersonalAccessToken)
            .Select(token => patAuditRules.Audit(token))
            .ToArray();

        var sshKeysAuditRules = new SshKeysAuditRules(data);
        var sshKeysResults = data
            .Tokens
            .Where(token => token.Kind == AccessTokenKind.SshKey)
            .Select(token => sshKeysAuditRules.Audit(token))
            .ToArray();

        var userAuditRules = new UserAuditRules(data);
        var userResults = data
            .Users
            .Where(user => user.IsRealUser)
            .Select(user => userAuditRules.Audit(user))
            .ToArray();

        createAuditData.Metadata.FinishCalculatingAuditAt = _dateTimeService.UtcNow();

        var audit = new Audit(createAuditData.Metadata)
        {
            PatAuditResults = patResults,
            SshKeysAuditResults = sshKeysResults,
            UserAuditResults = userResults,
        };

        return Task.FromResult(Result.Ok(audit));
    }
}