# 3. Licence model

- **Status:** Accepted
- **Recorded:** 2026-12-18, in retrospect. The decision predates this record: it took effect
  with release 1.4.0 on 2026-11-17.

## Context

Before release 1.4.0 the source of ADO Auditor was under a licence of its own, the "ADO
Auditor Business Source License". Its text is in the `LICENSE` file of the snapshot of release
1.2.0, the oldest commit of this repository. It allowed non-commercial use, internal testing,
research and teaching, and it prohibited commercial use, the distribution of modified
versions without consent and the publication of forks.

IT Titans GmbH develops the software and operates it as a service at https://ado-auditor.com.

## Decision

Since release 1.4.0 the model has these parts:

- **Public licence.** ADO Auditor is published under the GNU Affero General Public License,
  version 3 or any later version ([LICENSE](../../LICENSE), [NOTICE](../../NOTICE)).
  According to the [release notes of 1.4.0](../releases/v1.4.0.md), the earlier licence does
  not apply to that version and later ones.
- **Copyright.** IT Titans GmbH holds the copyright. `NOTICE` states that it is therefore not
  bound by the terms it grants to others.
- **Commercial licence.** A separate commercial licence is available from IT Titans GmbH for
  those whose situation the AGPL does not fit. `NOTICE` gives one example: running a modified
  version as a service without publishing the changes. The repository states no price and no
  terms; it names a contact address.
- **Contributions.** [CONTRIBUTING.md](../../CONTRIBUTING.md) requires contributors from
  outside IT Titans GmbH to sign the [Contributor Licence Agreement](../../CLA.md) before
  their first pull request is merged. The agreement leaves the copyright with the contributor
  and grants IT Titans GmbH the right to sublicense the contribution under any terms,
  including proprietary ones.
- **Name and logo.** "ADO Auditor", its logo and the name and logo of IT Titans are marks of
  IT Titans GmbH. The AGPL grants no right to use them, and a fork has to be published under
  a different name (`NOTICE`).

The hosted service is a separate matter from the licence of the source. Its pricing page
lists a free plan and announces a premium plan as upcoming, without a price.

## Why

Two reasons are recorded in the repository:

- For publishing the source, the landing page says: "A security tool you cannot inspect asks
  for trust it has not earned. We would rather hand you the source."
- For the agreement with contributors, `CONTRIBUTING.md` says that IT Titans GmbH also sells
  commercial licences and needs the right to license a contribution under both licences to
  keep that possible. `CLA.md` calls this the reason the agreement exists.

Why the earlier licence was given up, and why the AGPL was chosen over other free software
licences, was not recorded. The release notes of 1.4.0 and the message of its commit state the
change, not the reasoning.

## Consequences

- **Anyone may run, change and redistribute the software, also commercially,** under the
  terms of the AGPL. Who distributes it passes on the same freedoms and the source.
- **Running a modified version as a network service obliges the operator to offer its source
  to the users** (section 13 of the AGPL). Someone who wants to keep changes private needs
  the commercial licence.
- **The source of the hosted service has to be identifiable.** `main` holds the version that
  runs in production and every release carries a tag; see
  [Where the code lives](../development/repository.md) and
  [Releases](../development/releases.md), which name the licence as the reason that every
  release needs a new version.
- **Dependencies are restricted.** `CONTRIBUTING.md` rules out dependencies under a licence
  that is incompatible with the AGPL or that restricts commercial use.
- **One dependency has terms that depend on the user.** The PDF report is built with
  QuestPDF under its Community licence. According to `NOTICE`, that licence is free of charge
  for open-source projects, for non-profit and educational use and for companies below
  1,000,000 USD in annual gross revenue, and a paid QuestPDF licence may be required above
  that. Whoever operates the software has to check this for themselves.
- **Outside contributions depend on the agreement.** A pull request from outside cannot be
  merged without it. `CLA.md` carries the note "Draft — not yet in force" and says that it
  must be reviewed by legal counsel before contributions are accepted under it. The
  repository does not say how an outside contribution is handled until then.
- **There is no warranty** (sections 15 to 17 of the AGPL).
