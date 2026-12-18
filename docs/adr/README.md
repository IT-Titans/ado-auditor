# Decision records

A decision record states one decision that shapes ADO Auditor: the situation it was taken in,
what was decided, why, and what follows from it. The uncomfortable consequences belong in it
as well.

| No. | Decision | Status |
| --- | --- | --- |
| 1 | [No user accounts](0001-no-user-accounts.md) | Accepted |
| 2 | [Storage in process memory only](0002-storage-in-process-memory-only.md) | Accepted |
| 3 | [Licence model](0003-licence-model.md) | Accepted |
| 4 | [A domain model between the client and the rules](0004-domain-model-between-client-and-rules.md) | Accepted |

The first three records were written on 2026-12-18 for decisions that are older than that. Record 4 was written with the change it describes.
Where the repository does not say why a decision was taken, the record says so and does not
supply a reason after the fact.

## Adding a record

Copy the structure of an existing record: title, status, context, decision, reasons,
consequences. The file name is the next free number with four digits and a short title, for
example `0004-short-title.md`. A record is not rewritten when a decision changes. The new
decision gets a record of its own, and the status of the old one becomes "Superseded by" with
a link to it. Add the record to the table above.

[Architecture](../architecture.md) describes how the system works as a result of these
decisions.
