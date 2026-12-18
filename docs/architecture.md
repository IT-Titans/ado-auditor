# Architecture

This page describes how ADO Auditor works at run time: which parts exist, what happens between
submitting the audit form and downloading the report, and which data is held where and for how
long. It describes the code of release 1.6.0 and the changes listed in
[vNext](releases/vnext.md). The decisions behind it are recorded under
[adr/](adr/README.md).

## Components

| Part | Code | Role |
| --- | --- | --- |
| Browser | `frontend/app` | The Vue application: the audit form, the result pages, the export button. |
| Nuxt server | `frontend/server` | Renders the pages and forwards every request under `/api/` to the backend. It keeps no audit data. |
| Backend | `backend/src/AdoExport.Api` | The ASP.NET Core API. It starts audits, holds their data, answers the result pages and builds the PDF report. |
| | `backend/src/AdoExport.Client` | The client for the Azure DevOps REST API. Its models mirror the answers and declare what an answer can omit. |
| | `backend/src/AdoExport.Auditing` | The rules, the code that applies them and the domain model they work on (`Model`). It does not reference the client. |
| Azure DevOps | external | The source of the audited data, read with the token the user provides. |
| Azure Communication Services | external | Sends the mails of the backend to mailboxes of the operator. |
| OpenTelemetry collector or backend | external, optional | Receives the traces and metrics of the backend when `Telemetry:Exporter` names one. Nothing is sent by default, see [Telemetry](operations/telemetry.md). |

There is no database and no cache server. The one queue is the in-memory queue for the mails of the operators, see [Mails](#mails). The backend registers one cache
implementation, [`InMemoryCachingService`](../backend/src/AdoExport.Api/Services/Caching/InMemoryCachingService.cs),
which wraps a `MemoryCache` inside the backend process
([`HostingExtensions.AddCaches`](../backend/src/AdoExport.Api/HostingExtensions.cs)).

The application code in the browser only calls relative addresses under `/api/`. Those are
routes of the Nuxt server (`frontend/server/api`), which builds the address of the backend
from the setting `NUXT_API_URL` and the path of the incoming request
([`get-proxied-url.ts`](../frontend/server/utils/get-proxied-url.ts)).

## The flow of one audit

1. **Form.** The user fills in the form on `/audit`
   ([`FormStartAudit.vue`](../frontend/app/components/form/FormStartAudit.vue)): organisation
   name, personal access token, e-mail address, the accepted privacy policy and, optionally,
   the consent to anonymous logging. The browser sends these fields as JSON with
   `POST /api/audit`.
2. **Nuxt server.** The route `frontend/server/api/audit/index.post.ts` reads the body and
   passes it on to `POST /api/audit` of the backend. When `NUXT_PROXY_KEY` is set it adds
   two headers, the address of the visitor and the shared secret, so that the backend can
   count its rate limits per visitor
   ([`get-backend-headers.ts`](../frontend/server/utils/get-backend-headers.ts)).
3. **Start.** [`AuditController.StartAudit`](../backend/src/AdoExport.Api/Controllers/AuditController.cs)
   checks the input and creates the audit id with `Guid.NewGuid()`. The endpoint carries the
   rate limit policy `audit`, by default five starts per client address in ten minutes.
4. **Consent record.** Before anything is read from Azure DevOps, the backend sends a mail
   with the consent of the user to the mailbox configured as `UserConsent:Receiver`. If that
   mail cannot be sent, the request ends with HTTP 500 and no audit takes place.
5. **Credentials.** [`ScopedUserCredentialsBearer`](../backend/src/AdoExport.Api/Services/ScopedUserCredentialsBearer.cs)
   encrypts the token and puts it into the cache together with the organisation name, see
   [The personal access token](#the-personal-access-token).
6. **Reading.** [`AuditService.CreateAuditAsync`](../backend/src/AdoExport.Api/Services/AuditService.cs)
   calls [`RetrieveAuditDataService`](../backend/src/AdoExport.Client/AdoApi/RetrieveAuditDataService.cs),
   which reads the organisation through
   [`AdoApiClient`](../backend/src/AdoExport.Client/AdoApi/AdoApiClient.cs). Every request is a
   `GET` with the token in a Basic authorisation header:

   | Host | Path below `/{organisation}/_apis/` | Read for |
   | --- | --- | --- |
   | `vssps.dev.azure.com` | `graph/users` | all users |
   | `vssps.dev.azure.com` | `graph/groups` | all groups |
   | `vssps.dev.azure.com` | `graph/memberships/{descriptor}` | the members of the administrators group and of the groups nested in it, and the groups of every user |
   | `vsaex.dev.azure.com` | `userentitlements` | the list of user entitlements, in pages of 100 |
   | `vsaex.dev.azure.com` | `userentitlements/{id}` | the entitlement of each user with its project entitlements |
   | `vssps.dev.azure.com` | `tokenadmin/personalaccesstokens/{descriptor}` | the personal access tokens and SSH keys of every member and guest |

   One audit has at most four requests in flight at a time (`AdoApi:MaxDegreeOfParallelism`).
   A request that Azure DevOps answers with 429 is repeated by
   `ThrottlingRetryHandler` within the limits of the `AdoApi` settings.
   An answer that lacks a member the audit cannot go on without ends the audit, see [When the audit fails](#when-the-audit-fails).
7. **Dropping the credentials.** As soon as the reading has ended, with or without success,
   `AuditService` removes the credentials from the cache.
8. **Mapping.** [`AuditDataMapper`](../backend/src/AdoExport.Api/Services/Mapping/AuditDataMapper.cs), called by `AuditService` as soon as the client has returned, turns the answers into the [`OrganizationSnapshot`](../backend/src/AdoExport.Auditing/Model/OrganizationSnapshot.cs) of the domain model. It checks the required members, parses the validity of the tokens once and rejects an incomplete answer. No request is sent.
9. **Rules.** [`Auditor`](../backend/src/AdoExport.Auditing/Auditor.cs) applies the rules for
   personal access tokens, SSH keys and users to the collected data. This step sends no
   request.
10. **Caching.** `AuditService` stores the collected data and the audit compiled from it in
   the cache, both under the audit id.
11. **Answer.** The backend records the outcome and the duration of the audit as metrics and
    on a span, and queues a mail with metrics of the audit to the operator unless
    `AuditLogs:Enabled` is off. It does not wait for the mail. It answers with the audit id,
    the Nuxt server passes it on, and the browser navigates to `/audit/{id}`.
12. **Result pages.** The pages under `/audit/{id}` load their data from `GET /api/audit/{id}`
    and from the endpoints for users, tokens and rules, which take the audit id as the query
    parameter `auditId`. The backend answers them from the cache.
13. **Report.** The export button calls `GET /api/reports?auditId={id}`.
    [`PdfReportService`](../backend/src/AdoExport.Api/Reports/PdfReportService.cs) builds the
    PDF from the cached data with QuestPDF and returns it in the response. The file is not
    kept on the server.

The whole audit, steps 3 to 11, happens inside the one `POST /api/audit` request. There is no
background job: the browser waits for the answer. When the request to the backend is
cancelled, the backend stops sending requests to Azure DevOps.

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser
    participant N as Nuxt server
    participant A as Backend
    participant M as Azure Communication Services
    participant D as Azure DevOps

    B->>N: POST /api/audit (organisation, token, e-mail, consents)
    N->>A: POST /api/audit (same body)
    A->>A: create the audit id
    A->>M: consent mail
    M-->>A: sent
    A->>A: encrypt the token, cache it as userdata-{id}
    loop until everything is read
        A->>D: GET users, groups, memberships, entitlements, tokens
        D-->>A: JSON
    end
    A->>A: remove userdata-{id}
    A->>A: apply the rules
    A->>A: cache create-audit-data-{id} and audit-{id}
    A-)M: metrics mail, queued and sent in the background
    A-->>N: 200 with the audit id
    N-->>B: 200 with the audit id
    B->>N: GET /api/audit/{id}
    N->>A: GET /api/audit/{id}
    A-->>N: summary from the cache, or 410
    N-->>B: summary, or 410
    B->>N: GET /api/reports?auditId={id}
    N->>A: GET /api/reports?auditId={id}
    A-->>N: PDF built from the cache
    N-->>B: PDF
```

### When the audit fails

`RetrieveAuditDataService` turns the answers of Azure DevOps into errors, and
`AuditController` turns those into the response:

| Azure DevOps | Response of `POST /api/audit` |
| --- | --- |
| 404 | 401, "Organization not found" |
| 403 | 401, "PAT scopes are invalid or user lacks permissions" |
| 401, or an HTML sign-in page instead of JSON | 401, "PAT is invalid" |
| 429 after the retries are used up | 503 with a `Retry-After` header |
| no answer before the HTTP client gives up | 504 |
| an entry lacks a member the audit needs (for example `user.descriptor`), found by the client or by the mapping | 502, "Azure DevOps answered with incomplete data: 'user.descriptor' is missing or invalid" |
| anything else | 500 |

The message names the kind of entry and the member, never a value from the organisation. The audit is counted under the outcome `incomplete_answer`.

In each of these cases nothing is cached under the audit id, because the two cache writes of
step 10 are the last thing `CreateAuditAsync` does. The metrics mail is queued all the same and
names the reason, and the audit is counted under its outcome.

## The personal access token

The token passes through these places, in this order:

1. **Browser.** It is held in the state of the form component and sent once, in the body of
   `POST /api/audit`. The form is created in the browser only (`<ClientOnly>`), so there is no
   server-rendered form that a browser could submit as a query string.
2. **Nuxt server.** `audit/index.post.ts` reads the body and passes it on. It returns the
   organisation name and the audit id. The access log
   ([`01.common.ts`](../frontend/server/middleware/01.common.ts)) writes method, path,
   status and duration of a request, not its body.
3. **Model.** The backend binds the body to
   [`StartAuditModel`](../backend/src/AdoExport.Api/Controllers/Models/StartAuditModel.cs),
   whose property `Pat` holds the token as a string.
4. **Cache, encrypted.** `ScopedUserCredentialsBearer.ScopedAsync` encrypts the token with
   ASP.NET Core Data Protection. The protector is created for the audit id as its purpose and
   is time-limited: the ciphertext can be decrypted for the duration of `Caches:CacheExpiry`
   at most. The result is stored as `UserCredentials` (organisation name and encrypted token)
   under the cache key `userdata-{id}`.
5. **Client configuration, decrypted.**
   [`ClientConfigProvider`](../backend/src/AdoExport.Api/Configuration/ClientConfigProvider.cs)
   is a service with the lifetime of the request. On first use it reads `userdata-{id}`,
   decrypts the token and keeps the resulting `ClientConfig` for the rest of the request.
   `AdoApiClient` takes the token from there for the authorisation header of each request to
   Azure DevOps.
6. **Removal from the cache.** `AuditService.CreateAuditAsync` removes `userdata-{id}` in the
   `finally` block around the reading, so the entry is gone whether the reading succeeded,
   failed or was cancelled. The rules are applied after that.
   `ScopedUserCredentialsBearer` removes the entry once more in its own `finally` block,
   which covers a request that ends before the reading starts.
7. **End of the request.** `StartAuditModel` and `ClientConfigProvider` belong to the request
   and are released with it. The code does not overwrite the string; the memory is reclaimed
   by the garbage collector of the runtime.

This gives two lifetimes. The encrypted copy in the cache exists while the data is being read
from Azure DevOps. The plain token exists in objects of the request for as long as the
`POST /api/audit` request runs.

`Caches:CacheExpiry` is not the time the token is kept. It is the upper bound that would apply
to the cache entry and to the ciphertext if the removal in step 6 did not run.

The token is not part of the collected data, of the audit or of any mail, and none of the log
statements in `AdoApiClient`, `RetrieveAuditDataService` and `ThrottlingRetryHandler` writes
it.

## The audit id

The audit id is a random GUID, created with `Guid.NewGuid()` at the start of
`AuditController.StartAudit`. It is used as

- the key of the cache entries (`userdata-{id}`, `create-audit-data-{id}`, `audit-{id}`),
- the purpose of the Data Protection protector that encrypts the token,
- the reference in the consent mail and in the metrics mail,
- the last part of the address of the result pages, `/audit/{id}`.

The backend has no user accounts and registers no authentication
([`Program.cs`](../backend/src/AdoExport.Api/Program.cs)). Whoever presents an audit id can
read that audit until it expires: the summary (`GET /api/audit/{id}`), the users
(`/api/users`, `/api/users/{userId}`), the tokens (`/api/pats`, `/api/pats/{patId}`), the
rules (`/api/rules/pats`, `/api/rules/users` and the same with a rule id) and the PDF report
(`/api/reports`). The id grants nothing in Azure DevOps: no endpoint returns the token, and its
cached copy is removed before the audit is stored.

No endpoint deletes an audit, renews it or lists audits. An id that was never issued and an id
whose audit has expired get the same answer, HTTP 410 with "Audit not found or expired". The
frontend treats 410 as expired and sends the user back to the form.

The id appears in the address bar and the history of the browser, in whatever request log
the hosting platform in front of the containers keeps, in two log messages of the backend
(`AuditRepository` when an audit is not found, `FeedbackController` when feedback arrives) and
in the consent and metrics mails.
The access log and the error lines of the Nuxt server write `{id}` in its place
([Errors of the frontend](operations/frontend-errors.md)). It is not recorded in traces or
metrics either: the spans carry the route template and not the path or the query, see
[Telemetry](operations/telemetry.md#what-is-never-recorded).

## What is stored where and for how long

All cache entries live in the memory of the backend process. Their lifetime is the setting
`Caches:CacheExpiry` (`CACHES__CACHEEXPIRY`), 30 minutes in `appsettings.json` and
`.env.sample`. The validator refuses a value of one minute or less. The lifetime is absolute
and starts when the entry is written; reading an entry does not extend it.

| Data | Where | For how long | Removed by |
| --- | --- | --- | --- |
| Token, plain | objects of the `POST /api/audit` request in the backend | the duration of that request | the end of the request |
| Token, encrypted, with the organisation name | cache entry `userdata-{id}` | the reading from Azure DevOps | `AuditService` and `ScopedUserCredentialsBearer`; `CacheExpiry` as the upper bound |
| Collected data ([`OrganizationSnapshot`](../backend/src/AdoExport.Auditing/Model/OrganizationSnapshot.cs)) with the metadata of the audit | cache entry `create-audit-data-{id}` | `CacheExpiry` | expiry |
| Audit: the rule results per token, SSH key and user | cache entry `audit-{id}` | `CacheExpiry` | expiry |
| PDF report | built in memory for one request | that request | the end of the request |
| Rate limit counters per client address | memory of the backend process | the window, ten minutes by default | the rate limiter |
| Consent, metrics, feedback, contact and error mails | mailboxes of the operator | not determined by this repository | not determined by this repository |
| Log lines | standard output of the two containers | not determined by this repository | not determined by this repository |
| Traces and metrics | the exporter named by `Telemetry:Exporter`, none by default | not determined by this repository | not determined by this repository |
| Mails waiting to be sent | in-memory queue of the backend process, at most 100 | until the worker has sent them, or the stop of the host gives them up | the send, a full queue, the end of the process |

The collected data holds, for the audited organisation: the users with descriptor, display name, meta type and domain, the groups each user belongs to (descriptor-keyed, with the principal name), the descriptors of the organisation administrators, the access level of the users, and the details of every personal access token and SSH key (name, scope, validity, target accounts, owner). Mail addresses, project entitlements and the other members the rules and pages never read are dropped by the mapping and are not cached. It does not hold the tokens themselves: since 1.6.0 the fields that could carry token
material are not read from the answers of Azure DevOps.

The time the result pages show as "expires" is the creation time of the audit plus
`CacheExpiry`, calculated by the backend. The frontend setting `NUXT_PUBLIC_AUDIT_EXPIRE_TIME`
is only used for texts such as the FAQ and has to be kept equal to the backend setting by
hand.

When the entry `audit-{id}` is missing while `create-audit-data-{id}` still exists,
`AuditRepository` applies the rules to the collected data again and stores the audit anew.

The backend code writes no file and opens no database connection: the PDF is generated into a
byte array, and no logging provider is configured beyond the defaults of ASP.NET Core.
`AddDataProtection()` is called without further configuration, so where the key ring of Data
Protection is kept follows the defaults of the framework and the hosting environment.

### Mails

The backend sends plain-text mails through Azure Communication Services to addresses from its
configuration. None of them contains the token or data read from the organisation.

| Mail | Sent when | Content |
| --- | --- | --- |
| User consent | before an audit, and with a feedback or contact submission | the e-mail address the user entered, the time and the form it came from; for an audit and for feedback the audit id; for an audit whether anonymous logging was accepted |
| Audit metrics | at the end of every audit that got past the consent mail, successful or not, unless `AuditLogs:Enabled` is `false` | the audit id; on success the times of request and creation and the duration of the reading; on failure the reason; the organisation name only if the user accepted anonymous logging |
| Error report | on an unhandled exception, unless `ErrorReports:Enabled` is `false` | the trace id of the request, the message and the stack trace of the exception |
| Feedback | when the feedback form is sent | the audit id, name, e-mail address and text |
| Contact inquiry | when the contact form is sent | name, e-mail address, phone number and message |

The e-mail address from the audit form is used for the consent mail and nowhere else.

The consent, feedback and contact mails are waited for: a request that cannot send its consent mail ends with HTTP 500 and no audit takes place. The audit metrics mail and the error report mail are not. They are put into [`MailQueue`](../backend/src/AdoExport.Api/Services/Notifications/MailQueue.cs), a bounded queue of 100 mails that one background worker empties in order. The request does not wait for it. When the queue is full, the new mail is dropped, logged and counted, and the request is answered as usual. A mail that fails to send is logged and counted, and the worker carries on. When the host stops, it first stops the web server and then the queue, which sends what it holds for as long as the host allows, 30 seconds by default, and logs how many mails it gave up. The queue is in memory only, see [Telemetry](operations/telemetry.md#the-mail-queue).

## Restarts and more than one instance

Everything an audit consists of lives in the memory of one backend process. Two things follow
from the code:

- **A restart ends every audit.** When the backend process stops, for a deployment or for any
  other reason, all cached audits are gone and an audit that is being created fails. The
  result pages then answer as for an expired audit. The user has to start a new audit, which
  needs the token again. Mails of the operators that are queued and not sent yet are sent first,
  within the time the host allows, and are lost when the process ends by force.
- **An audit exists in one instance only.** The cache and the rate limit counters are not
  shared between processes. With two backend instances a request for an audit id that reaches
  the other instance is answered with 410, and each instance counts its rate limits alone.
  The repository contains nothing that routes requests by audit id. Before release 1.5.5 the
  collected data could be kept in Redis instead. That option was removed because nobody used
  it, see [ADR 2](adr/0002-storage-in-process-memory-only.md).

The Nuxt server keeps no audit data, so these limits concern the backend. How many instances
the hosted service runs is not recorded in this repository.

## Trust boundaries

**Browser and Nuxt server.** This is the public side. The token crosses it once, in the body
of `POST /api/audit`. Everything the browser receives afterwards is addressed by the audit id.

**Nuxt server and backend.** The Nuxt server forwards requests and adds nothing but the two
rate limit headers. The backend does not authenticate its callers. The shared secret
(`NUXT_PROXY_KEY` and `RATELIMITING__TRUSTEDPROXYKEY`) only decides whether the backend
believes the visitor address that the Nuxt server passes on
([`ClientAddressResolver`](../backend/src/AdoExport.Api/RateLimiting/ClientAddressResolver.cs));
it does not restrict who may call the API. A caller that reaches the backend directly is
limited by its own address and needs an audit id to read an audit, like everyone else. Whether
the backend can be reached from outside is a matter of the hosting and not visible here.

**Backend and Azure DevOps.** The backend calls two fixed hosts over HTTPS and sends `GET`
requests only. The organisation name is the one part of these addresses that comes from the
user. It is checked against the naming rules of Azure DevOps
([`OrganizationNameAttribute`](../backend/src/AdoExport.Api/Controllers/Models/OrganizationNameAttribute.cs))
and escaped as a path segment. What the backend can read is bounded by the scopes of the
token and the rights of its owner.

**Backend and the mailboxes.** Mails leave the system for mailboxes of the operator. Their
content is listed above.

**Backend and the telemetry backend.** With `Telemetry:Exporter` at `Otlp`, traces and metrics leave the system for an OpenTelemetry collector or backend that the operator names. What they hold is limited by `ActivityScrubber` and by the dimensions of the instruments: no token, no body, no mail address, no audit id, no organisation name except on the audit span with the consent of the user, and no name from the audited organisation, see [Telemetry](operations/telemetry.md#what-is-never-recorded). By default nothing leaves.

**The operator.** Whoever runs the backend can see what its process holds: the token while
the request runs, the collected data and the audit until they expire. A user of the hosted
service trusts IT Titans GmbH with that; someone who does not want to can run the software
from this repository.
