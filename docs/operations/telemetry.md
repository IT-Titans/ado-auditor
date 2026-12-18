# Telemetry

The backend can send traces and metrics to an OpenTelemetry collector or backend, so that audits, unhandled exceptions and the mail queue can be counted, correlated and alerted on. This page lists the settings, every signal with its dimensions, what is never recorded, and how to look at it on a laptop. It describes the code of the branch that adds it; the release notes say in which release it ships.

By default nothing is sent. With `Telemetry:Exporter` at `None` the SDK is not registered, no instrumentation listens, and the service does what it did before, with one change: the audit metrics mail and the error report mail now go through a queue, see [The mail queue](#the-mail-queue).

## Settings

| Setting | Environment variable | Default | Meaning |
| --- | --- | --- | --- |
| `Telemetry:Exporter` | `TELEMETRY__EXPORTER` | `None` | `None` sends nothing. `Console` writes traces and metrics to the standard output of the process. `Otlp` sends them over OTLP. Anything else stops the start with an error. |
| `AuditLogs:Enabled` | `AUDITLOGS__ENABLED` | `true` | Whether the audit metrics mail is sent. When it is `false`, `AuditLogs:Sender` and `AuditLogs:Receiver` are not required. |
| `ErrorReports:Enabled` | `ERRORREPORTS__ENABLED` | `true` | Whether the error report mail is sent. When it is `false`, `ErrorReports:Sender` and `ErrorReports:Receiver` are not required. |

The consent mail, the feedback mail and the contact mail have no switch. The consent mail is the record of the consent of the user: it is sent before the audit, waited for, and an audit does not start without it.

With `Otlp`, the exporter reads where to send from the standard variables `OTEL_EXPORTER_OTLP_ENDPOINT`, `OTEL_EXPORTER_OTLP_HEADERS`, `OTEL_EXPORTER_OTLP_PROTOCOL` and the others the OTLP exporter documents; the backend has no settings of its own for them. The exporter defaults to gRPC on `localhost:4317`. The headers can carry a credential, so they belong in the secret settings of the hosting platform and not in a file of this repository. The metric export interval is 60 seconds for OTLP and 10 seconds for the console exporter, unless `OTEL_METRIC_EXPORT_INTERVAL` says otherwise.

The service reports itself as `ado-auditor-backend`. Its resource carries `service.version` and, when the image was built with `ADOAUDITOR_SOURCE_COMMIT`, `vcs.ref.head.revision` with the commit.

## Where to look

| Question | Signal |
| --- | --- |
| How many audits ran, and how did they end? | `ado_auditor.audits` by `outcome` |
| How long do audits take? | `ado_auditor.audit.duration` by `outcome` |
| Are there unhandled exceptions, and of which type? | `ado_auditor.unhandled_exceptions` by `exception.type`; the server span of the request has status `Error` and an `exception` event with the type |
| Is Azure DevOps throttling or timing out? | `ado_auditor.audits` with `outcome` `throttled` or `timed_out`; `http.client.request.duration` by `http.response.status_code` |
| Do mails go out? | `ado_auditor.mail_sends` by `result` |
| Does the mail queue lose mails? | `ado_auditor.mails_dropped`, by `mail` and `reason` |
| What did one request do? | The trace: server span, audit span below it, one client span for each call to Azure DevOps |

Worth an alert: `ado_auditor.mails_dropped` above zero, a share of `failed` among `ado_auditor.audits`, and any `ado_auditor.unhandled_exceptions`.

## Signals

### Metrics

The meter is called `AdoAuditor`. Every dimension is a fixed set of values or a type name; none comes from a request.

| Instrument | Type, unit | Dimensions | Recorded |
| --- | --- | --- | --- |
| `ado_auditor.audits` | counter, `{audit}` | `outcome` | when an audit ends, in the place the audit metrics mail is queued from |
| `ado_auditor.audit.duration` | histogram, `s` | `outcome` | with the counter; from the start of the audit, after the consent mail, until its outcome is known |
| `ado_auditor.unhandled_exceptions` | counter, `{exception}` | `exception.type` | when an exception reaches the exception middleware |
| `ado_auditor.mails_dropped` | counter, `{mail}` | `mail`: `audit_metrics`, `error_report`; `reason`: `queue_full`, `shutting_down` | when the queue does not take a mail |
| `ado_auditor.mail_sends` | counter, `{mail}` | `mail`; `result`: `sent`, `failed` | when the worker has handled a queued mail |

The buckets of `ado_auditor.audit.duration` end at 0.5, 1, 2, 5, 10, 20, 30, 60, 120 and 300 seconds, because the defaults of the SDK are made for milliseconds.

The values of `outcome` mirror the cases of `AuditController.StartAudit`:

| `outcome` | Case | Answer |
| --- | --- | --- |
| `succeeded` | the audit finished | 200 |
| `organization_not_found` | Azure DevOps answered 404 | 401 |
| `token_rejected` | Azure DevOps answered 401 or its sign-in page | 401 |
| `missing_permissions` | Azure DevOps answered 403 | 401 |
| `throttled` | 429 after the retries | 503 |
| `timed_out` | no answer in time | 504 |
| `incomplete_answer` | Azure DevOps answered, but an entry lacks a member the audit needs | 502 |
| `cancelled` | the caller went away | none |
| `failed` | anything else, including an exception | 500 |

The instrumentation adds its own metrics, among them `http.server.request.duration` (with `http.route`, never the path), `http.client.request.duration` (with `server.address`), the Kestrel connection metrics and the metrics of the rate limiter.

### Spans

The activity source is called `AdoAuditor`.

| Span | Kind | Attributes |
| --- | --- | --- |
| `ado_auditor.audit` | internal, child of the server span | `outcome` as above. `ado_auditor.organization` with the organisation name, only when the user accepted anonymous logging. Status `Error` for `failed`, `timed_out`, `throttled` and `incomplete_answer`; the other outcomes are the input or the decision of the user and leave it unset. |
| `GET api/Audit/{auditId:guid}` and the like | server, from ASP.NET Core | `http.request.method`, `http.route`, `http.response.status_code`, `url.scheme`, `server.address`, `server.port`, `network.protocol.version`, `error.type`. The name carries the route template. An unhandled exception adds the event `exception` with the attribute `exception.type`, and sets the status to `Error`. |
| `GET` | client, from the HTTP client | `http.request.method`, `http.response.status_code`, `server.address`, `server.port`, `url.scheme`, `network.protocol.version`, `error.type`, and `ado.api.area`: `graph`, `userentitlements`, `tokenadmin` or `other` for a call to Azure DevOps |

`GET /healthz` leaves no span.

## What is never recorded

| Never | How it is kept out |
| --- | --- |
| The personal access token and the `Authorization` header | No instrumentation option that records headers is switched on, and `ActivityScrubber` drops every attribute that is not on its list. The token is also in no metric dimension. |
| Request and response bodies | The instrumentation does not record bodies. |
| Mail addresses | The address from the form is used in the consent mail only. It is in no attribute and no dimension. |
| The audit id | It is an access key. The server span carries the route template, `http.route`, and `url.path` and `url.query` are removed, so neither the id in `/api/audit/{id}` nor the one in `?auditId=` is exported. The audit span carries no id. |
| The organisation name and the descriptors of users | The URL of a call to Azure DevOps holds both. `url.full` is removed, and the span keeps the host and the area (`ado.api.area`). The organisation name is recorded on the audit span only with the consent of the user, exactly as the metrics mail handles it, and never as a dimension of a metric, where it would have no bound. |
| The message and the stack trace of an exception | They can hold values from the audited organisation, such as an id in a failed lookup. Only the type is recorded. Message and stack trace stay in the log and in the error report mail. |

`ActivityScrubber` is a processor registered ahead of the exporter, so the exporter only sees what is left. It keeps a list of attributes that may stay and removes every other attribute of the spans of the instrumentation, so an attribute that a later version of the libraries adds is dropped until somebody puts it on the list. The spans of the `AdoAuditor` source pass untouched, because they hold only what `AuditorTelemetry` puts there.

Tried without the scrubber on 18 December 2026, on .NET 10 with version 1.22.0 of the OpenTelemetry libraries, the instrumentation recorded `url.path` with the audit id and `url.query` with the parameter names on the server span, and `url.full` with the whole path, organisation name and user descriptor on the client span. Only the values of the query were replaced, by `Redacted` on the server span and by `*` on the client span. The tests in `backend/tests/AdoExport.Api.Tests/Telemetry` send an audit, a result request for every kind of route and a call with a descriptor through the real pipeline and check every attribute, name and event of the exported spans for the id, the organisation name, the descriptor, the token and the mail address. They fail without the scrubber.

The log is not part of this. The backend writes the audit id into two log messages, see [Architecture](../architecture.md#the-audit-id), and this change exports no logs.

## Switching the mails off

The mails stay on until you switch them off. Once an exporter is in place and the signals above reach somebody who looks at them:

1. Set `TELEMETRY__EXPORTER` and, for `Otlp`, the `OTEL_EXPORTER_OTLP_*` variables, and check that `ado_auditor.audits` arrives.
2. Set `AUDITLOGS__ENABLED=false` to stop the metrics mail, and `ERRORREPORTS__ENABLED=false` to stop the error report mail. Their sender and receiver can then be left empty.

The audit metrics mail holds the times of the request and the reason of a failure, and with consent the organisation name. The metrics hold the outcome and the duration; the organisation name is on the span only. The error report mail holds the message and the stack trace of the exception, which the telemetry does not. Whoever switches that mail off finds them in the log by the trace id of the request, which is in the log line `Got an unhandled error`.

## The mail queue

The audit metrics mail and the error report mail are for the operators, so the request must neither wait for them nor fail because of them. They go through a bounded queue in memory, which one background worker empties, one mail after another.

- **Full queue.** The queue holds 100 mails. When it is full, the new mail is dropped, a warning is logged and `ado_auditor.mails_dropped` counts it with the reason `queue_full`. The request is not delayed, and its answer does not change.
- **Failed send.** A failed send is logged as an error and counted by `ado_auditor.mail_sends` with the result `failed`. The worker goes on with the next mail.
- **Shutdown.** When the host stops, it stops its web server first, so the requests in flight can still queue their mails. The queue then stops accepting, which counts as `shutting_down` for a mail that arrives late, and sends what it holds. The host gives the stop `HostOptions.ShutdownTimeout`, which is 30 seconds and which this service does not change. When that time is up, the remaining mails are given up and the number is logged as a warning. How long the hosting platform waits before it ends the container by force is a setting of the platform and not visible in this repository.
- **What the queue does not do.** It is in memory only. A crash or a stop by force loses what it holds, as the mails that were sent without a queue were lost before.

## Trying it locally

With the console exporter, from the root of the repository, in a POSIX shell, with the settings a local start needs (see [Backend Development](../development/backend.md)):

```sh
TELEMETRY__EXPORTER=Console dotnet run --project backend/src/AdoExport.Api --launch-profile http
```

Every request prints its span, and the metrics follow every ten seconds. The `http` launch profile listens on `http://localhost:5279`, so `curl http://localhost:5279/api/version` is enough to see a span. Look for `http.route`, check that no path with an id appears, and start an audit to see `ado_auditor.audit`.

To look at OTLP without an account, point `OTEL_EXPORTER_OTLP_ENDPOINT` at a local collector or at a tool that accepts OTLP, and set `TELEMETRY__EXPORTER=Otlp`. The repository ships none.

## Azure Monitor and Application Insights

The backend has no Azure Monitor exporter, and this change adds none. Application Insights takes OTLP through an OpenTelemetry collector that has the Azure Monitor exporter: point `OTEL_EXPORTER_OTLP_ENDPOINT` at the collector and let it forward. The other way is to add the Azure Monitor exporter to the backend later, as one more branch where `TelemetryExtensions` chooses the exporter. Either way the scrubber stays in front of it.
