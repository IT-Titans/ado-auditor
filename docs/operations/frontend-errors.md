# Errors of the frontend

This page says where the errors of the frontend end up, what is written about them and what
is never written. It covers the Nuxt server and the browser. The backend has its own
logging.

## Where to look

Every error is one line of JSON on the **standard output of the frontend container**. The
hosting platform collects that output, and how long it keeps it and how you search it is a
matter of the platform and not part of this repository. Nothing is sent to a third party.

The same stream carries the access log and the plain `console` output of the server. Those
lines are not JSON, so a search for the structured lines can start with `{"time":`. To tell
the two origins apart, filter on `source`:

| `source` | Where the error happened |
| --- | --- |
| `nuxt-server` | In the Nuxt server: a route that failed, the page renderer, an error that was reported by code |
| `browser` | In a browser: a Vue error, an uncaught error, an unhandled promise rejection. Only when browser reporting is switched on |

## The line

One event is one line, with these fields and no others:

| Field | Content |
| --- | --- |
| `time` | When the line was written, ISO 8601 in UTC |
| `level` | `error` (`warn` is reserved) |
| `source` | `nuxt-server` or `browser` |
| `message` | The message of the error, at most 500 characters |
| `stack` | The stack trace, at most 4000 characters. Left out when there is none |
| `path` | The request path or the path of the page, at most 200 characters, without query string. Left out when there is none |
| `status` | The HTTP status that went with the error. Only for `nuxt-server`, left out when there is none |
| `commit` | The commit the frontend image was built from, as `/api/version` reports it, or `null` when the build did not set it |

A line of the Nuxt server:

```json
{"time":"2026-12-18T09:26:17.123Z","level":"error","source":"nuxt-server","message":"Proxy error","stack":"Error: Proxy error\n    at createError$1 (.output/server/chunks/_/nitro.mjs:775:15)\n    at Object.handler (.output/server/chunks/routes/api/audit/_id_.mjs:24:11)","path":"/api/audit/{id}","status":500,"commit":"59ea64d0123456789abcdef0123456789abcdef0"}
```

A line of a browser:

```json
{"time":"2026-12-18T09:26:16.761Z","level":"error","source":"browser","message":"[GET] \"/api/users\": 410 Gone","stack":"FetchError: x\n    at fetch (/_nuxt/a.js:1:2)","path":"/audit/{id}/users/{id}","commit":"59ea64d0123456789abcdef0123456789abcdef0"}
```

Both lines come from a local run of the built server. In the stack of the first one the
file paths are shortened to start at `.output`, and frames are left out.

## Which errors of the server are written

The server plugin `server/plugins/error-log.ts` listens to the Nitro hook `error`, which
Nitro calls for an error in a request handler, in the page renderer and for what code
reports with `captureError`.

The rule is the status of the error:

- **Status 500 or above, or no status at all:** written. This is a failure of the frontend
  itself or of its connection to the backend: a handler that threw, a route that could not
  reach the backend (`Proxy error`), a rendering error.
- **Status below 500:** not written. These are answers to requests that could not be served
  as asked, and the caller learns what to do from the status: 404 for an unknown address,
  410 for an expired audit, 400, 401 or 429 passed on from the backend. They happen in normal
  operation and would bury the lines that matter.

Two consequences of how the routes are built:

- A response of the backend is passed through by the proxy routes as a response, not as an
  error. A 500 of the *backend* does not produce a line here; look in the log of the backend.
- A route that turns every failure into a fixed status below 500 hides it from this rule.
  `GET /api/reports` answers an unreachable backend with 401, so that failure is not written.

## Errors of the browser

Reporting from browsers is **off by default**. Collecting error reports from visitors is a
decision of the operator, and the privacy policy has to cover it. To switch it on, set

```
NUXT_PUBLIC_ERROR_REPORTING=true
```

on the frontend container. The setting is read when the server starts. With it off, the
browser plugin registers nothing, and `POST /api/client-errors` answers 204 without reading
or logging anything. The logging of server errors does not depend on the setting.

With it on, the browser reports three kinds of error to `POST /api/client-errors`: errors
caught by Vue (`vue:error`), uncaught errors (`error` on `window`) and unhandled promise
rejections. A report holds the `message` and `stack` of the error and `location.pathname`.
The state of a form, the token and the body of a response are not part of it.

The route does not forward anything to the backend. It always answers 204, also for a
report it dropped, and never returns any of the input.

The route takes a report from anyone who can reach the site, without a sign-in, like every
other route of the frontend. A line with the source `browser` is therefore what a client
claimed, within the limits below, and not something the server observed.

### Limits against flooding

- **Per page load, in the browser:** at most 5 different errors are sent. An error with the
  same message and stack as an earlier one is dropped. A report that fails to send is
  dropped without a retry and without a report of its own failure.
- **In the route, per instance:** at most 30 lines per minute, all visitors together. The
  rest is dropped without a trace in the answer. The counter lives in the memory of the
  process, so two instances each allow 30. The access log still shows every request.
- **Size:** a body over 16 KiB is dropped without being read to the end. The fields are cut
  to the lengths above. A body that is not JSON, not an object or has no `message` is dropped
  and does not use up the limit.

## What is never logged

- the body of a request or response
- headers and cookies
- the IP address of the visitor and the user agent
- query strings and fragments
- any field other than the eight above: the route reads `message`, `stack` and `path` from a
  report and ignores everything else

The audit id is the only key to an audit, so no line may contain it. Every text field goes
through one function (`server/utils/sanitize-log.ts`) before it is written:

| Input | Written |
| --- | --- |
| `/audit/3f2b8c1e-9a4d-4e57-b6c0-1d2e3f4a5b6c/users?tab=1#top` | `/audit/{id}/users` |
| `[GET] "https://host.example/api/pats?auditId=3f2b8c1e-9a4d-4e57-b6c0-1d2e3f4a5b6c": 410` | `[GET] "/api/pats": 410` |
| `/audit/3f2b8c1e-9a4d-4e57-b6c0-1d2e3f4a5b6c/users/aad.OGE3ZjFl` | `/audit/{id}/users/{id}` |

In detail: a GUID, with or without dashes, becomes `{id}`; an absolute URL is reduced to its
path; the query string and fragment of a path are dropped; the segment after `users` and
`pats` in a path becomes `{id}`, because the identifier of a user in Azure DevOps names a
person; fields are cut to their length after that, so no part of a GUID survives a cut.
Line breaks and control characters in a field are encoded by JSON and cannot split a line.

The sanitiser works on what it can recognise. It cannot know that a free-text message
contains a name. The messages of errors come from code, not from users, but an error that
quotes user input would carry it into the line.

## What the access log writes

The access log of the server is a separate stream in another format: one line per request
with method, path, status and duration. The path goes through the same function as the
error lines, so the audit id and the identifier of a user are written as `{id}` and the
query string is left out:

```
[12/18/2026, 09:26:17] GET /api/audit/{id} 200 - 41ms
```

See [the audit id](../architecture.md#the-audit-id) for the other places the id appears.
