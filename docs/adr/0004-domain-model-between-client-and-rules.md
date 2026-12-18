# 4. A domain model between the client and the rules

- **Status:** Accepted
- **Recorded:** 2026-12-18, with the change that introduced it (issue #23).

## Context

The rules, the repositories, the facades and the PDF report used the models of the client
(`UserDto`, `SessionTokenDto`, `RawAuditData` and others) directly. Those models mirror the
answers of Azure DevOps, so a member that the service leaves out is a `null` in them. The
client project switched nullable annotations off for them (`#nullable disable`), which left
the compiler blind to that. A missing member surfaced as a `NullReferenceException` or a
`FormatException` somewhere in a rule, as an HTTP 500 without a hint of what was missing. The
rules and their tests also had to know how Azure DevOps names and encodes things: the meta
type of a user as a string, the validity of a token as text, a token and an SSH key as the
same type told apart by a flag.

A measurement on a real organisation on 2026-12-18 showed what the service really omits: for
84 of 111 users (service identities) `directoryAlias` and `metaType` are missing, and the
mail address is empty. All other members read by the code were present.

## Decision

- **Domain types owned by the rules.** `AdoExport.Auditing.Model` holds the types the rules
  work on: `OrganizationUser`, `OrganizationGroup`, `AccessToken` (a personal access token and
  an SSH key are one type with a kind), `UserEntitlement`, `AccessLevel` and the
  `OrganizationSnapshot` that contains them. They are immutable, enums replace strings, the
  validity of a token is an instant that is parsed once, and they hold only members that
  something reads.
- **No reference from the rules to the client.** `AdoExport.Auditing` and its tests do not
  reference `AdoExport.Client`. A test in `AdoExport.Api.Tests` fails if the auditing assembly
  does so again.
- **The mapping lives in the API project.** `AuditDataMapper` in `AdoExport.Api` is the one
  place that sees both the client models and the domain model. It is written by hand, not
  generated, because it checks members and parses values as it goes. `AuditService` calls it
  right after the client returned.
- **Required members.** A member is required in the domain model only if both hold: today's
  code dereferences or parses it unconditionally for every entry (so a missing one already
  ended the audit), and the measurement does not contradict it. Everything else is optional
  and handled the way it was handled before. The required members are the descriptor of a
  user, the authorisation id, validity start and end and the scope of a token, and the
  descriptor of the user of an entitlement.
- **An incomplete answer is an error with a name.** It fails with `IncompleteAnswerError`,
  which names the kind of entry and the member (`token.validFrom`) and never a value. The API
  answers 502 with that message and counts the audit under the outcome `incomplete_answer`.
- **Honest nullable annotations in the client models.** No file under `backend/src` contains
  `#nullable disable`, and the CI job `Backend` fails when one does. Where the client code
  used to dereference a missing member, it throws `IncompleteAnswerException`, which
  `RetrieveAuditDataService` turns into the same error.

## Why

The rules need a vocabulary of their own. What a user is (member, guest, build identity) and
when a token is valid are questions of the audit, not of the wire format, and they should not
change when Azure DevOps changes an answer. Parsing once at the boundary moves failures to the
one place where the cause is known. Keeping the mapping in the API project lets the two
libraries stay free of each other: the client does not know the rules and the rules do not
know the client. The required members follow the code that exists, not a guess about what
Azure DevOps promises, so the change does not turn an audit that worked into one that fails.

## Consequences

- A change in the answers of Azure DevOps now touches the client models and the mapper, not
  the rules.
- Where a required member is missing, the audit ends with a readable 502 instead of a 500
  somewhere in a rule. The frontend does not know the status and shows its generic message
  for it. Teaching it the status is a separate change.
- A member that nothing read (project entitlements, the mail address of a user, the group
  descriptor list) is no longer cached with the audit. A new rule that needs one has to add it
  to the domain model and the mapper.
- A group without a principal name is not the administrators group. Before, it made the admin
  rule throw.
- The required members for tokens and memberships rest on the code, not on a measurement,
  because no measurement of those answers exists yet.
