# 1. No user accounts

- **Status:** Accepted
- **Recorded:** 2026-12-18, in retrospect. The decision predates this record: the oldest
  commit of this repository, the snapshot of release 1.2.0 from August 2025, already has no
  accounts.

## Context

ADO Auditor reads an Azure DevOps organisation with a personal access token that the user
enters, and shows the findings in the browser. The data of an audit contains personal data of
the members of that organisation: names, mail addresses, group memberships and the details of
their personal access tokens and SSH keys. The person who started the audit needs access to
the result for a while after it was created.

## Decision

The service has no user accounts, no sign-in and no session. An audit is reached through its
audit id, a random GUID that the backend creates when the audit starts and that becomes part
of the address of the result pages. Presenting the id is the only condition for reading the
audit.

The code states this in two places. A comment in
[`Program.cs`](../../backend/src/AdoExport.Api/Program.cs) says that the service has no
accounts and that what protects it is the audit key together with the rate limits; the call to
`UseAuthorization()` was removed there because no authentication was registered and no
endpoint asked for it. The remarks on
[`RateLimitingConfiguration`](../../backend/src/AdoExport.Api/Configuration/RateLimitingConfiguration.cs)
name the IP address as the only identity of a client.

The e-mail address in the audit form does not create an account. It goes into the consent
mail that the backend sends to the operator before the audit, and is used nowhere else.

## Why

The reason was not recorded. The history before release 1.4.0 is not part of this repository
(see [Where the code lives](../development/repository.md)), and neither the commits here nor
the documentation say why accounts were left out.

What the decision achieves can be read from the code. The service keeps no table of users, no
passwords and no sessions, which is what allows it to run without a database
([ADR 2](0002-storage-in-process-memory-only.md)). A result can be passed on by passing on its
address.

## Consequences

- **The address is the key.** Whoever has the address of an audit can read all of it and
  download the report until it expires. The audit id appears in the history of the browser,
  in the access log of the Nuxt server, in two log messages of the backend and in the consent
  and metrics mails. [Architecture](../architecture.md#the-audit-id) lists the places.
- **Access cannot be withdrawn.** There is no endpoint that deletes an audit or invalidates
  its id. An address that got into the wrong hands stays valid until the audit expires, 30
  minutes after its creation in the default configuration.
- **There is no way back to an audit.** A user cannot list earlier audits, and an expired one
  cannot be reopened. A new audit needs the token again.
- **Unknown and expired look the same.** The backend answers both with HTTP 410, and the
  frontend tells the user that the audit has expired.
- **Limits are counted per address, not per person.** Rate limiting uses the IP address of
  the client. The code calls this a weak identity that a determined caller changes. Several
  users behind one address share a budget.
- **Consent is not tied to a verified identity.** The consent record holds the e-mail address
  as the user typed it. Nothing in the code verifies that the address belongs to the person
  who started the audit.
- **Authorisation would be new work.** No endpoint has an authorisation check to build on. A
  feature that needs to know who the user is, such as a list of one's own audits, would have
  to add authentication first.
