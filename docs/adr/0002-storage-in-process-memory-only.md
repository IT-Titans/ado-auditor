# 2. Storage in process memory only

- **Status:** Accepted
- **Recorded:** 2026-12-18, in retrospect. The decision predates this record: the snapshot of
  release 1.2.0 from August 2025 already runs with the memory cache as its default. The
  alternative it still offered was removed with release 1.5.5 on 2026-12-03.

## Context

An audit produces two things that have to be available for the result pages and the PDF
report: the data read from the Azure DevOps organisation, and the audit compiled from it.
While the data is being read, the backend also needs the personal access token of the user.

All of this is sensitive. The collected data lists the members of the organisation with their
mail addresses, memberships and entitlements, and the details of their tokens and SSH keys.

## Decision

Everything the backend keeps about an audit lives in a `MemoryCache` inside the backend
process and nowhere else. There is no database, no file and no external cache.
[`HostingExtensions.AddCaches`](../../backend/src/AdoExport.Api/HostingExtensions.cs)
registers a single store,
[`InMemoryCachingService`](../../backend/src/AdoExport.Api/Services/Caching/InMemoryCachingService.cs),
and three caches on top of it that differ in the prefix they put in front of the audit id:

| Cache key | Content |
| --- | --- |
| `userdata-{id}` | the organisation name and the encrypted token, while the data is being read |
| `create-audit-data-{id}` | the collected data and the metadata of the audit |
| `audit-{id}` | the audit: the rule results per token, SSH key and user |

Every entry gets the same absolute lifetime, `Caches:CacheExpiry`, which is 30 minutes in the
default configuration. The entry with the token is removed earlier, as soon as the reading has
ended. [Architecture](../architecture.md#what-is-stored-where-and-for-how-long) describes the
lifetimes in detail.

Up to release 1.5.4 the setting `Caches:CacheType` could move the collected data to Redis. The
credentials and the compiled audit stayed in process memory even then. Release 1.5.5 removed
the Redis path.

## Why

For the removal of Redis the reason is recorded in the message of commit `e6b18a0` (pull
request #42) and in the [release notes of 1.5.5](../releases/v1.5.5.md): neither environment
that IT Titans operates used the option, it had no tests, and the local Compose setup started
a Redis container that the API never talked to.

For the credentials, the [release notes of 1.2.0](../releases/v1.2.0.md) list three changes
under improved security: storing them explicitly in memory, restricting their availability to
what is needed to fetch the data, and encrypting them with a time limit.

Why the audit data is held in memory and not in a database was not recorded. What the
repository shows is that the service presents this property to its users. The FAQ below the
audit form says that the collected data and the result are held in memory for the configured
time and deleted after that, and the overview page of an audit carries the line "Audit data
is not persisted".

## Consequences

- **A restart loses every audit.** A deployment, a crash or a restart of the backend removes
  all cached audits, and an audit that is being created at that moment fails. Users see the
  same message as for an expired audit and have to start again, with a token that they may
  have revoked in the meantime.
- **An audit exists in one backend instance.** The cache is not shared. With more than one
  backend instance, a request for an audit that reaches another instance than the one that
  created it is answered with HTTP 410. The repository contains no routing by audit id and,
  since 1.5.5, no shared store. The rate limit counters are kept per process as well, so each
  instance would count alone.
- **Memory grows with use.** The `MemoryCache` is created with its default options, without a
  size limit. Each audit keeps the complete collected data of its organisation in memory until
  it expires. What bounds the total is the lifetime and the rate limit on starting audits.
- **The lifetime is fixed.** It is absolute, starts when the audit is stored and is not
  extended by reading. A user cannot keep an audit longer. The PDF report is the only way to
  keep a result.
- **There is no history.** Audits cannot be compared over time, and the operator cannot look
  at an audit after the fact, for support or otherwise.
- **Little is left to delete.** After the lifetime an audit can no longer be read from the
  backend. What persists outside it are the mails to the operator (the consent record and
  the metrics) and the log lines. How long those are kept is not determined by this
  repository.
- **Two settings have to agree.** The frontend shows the lifetime from its own setting,
  `NUXT_PUBLIC_AUDIT_EXPIRE_TIME`, which has to be kept equal to `CACHES__CACHEEXPIRY` by
  hand.
