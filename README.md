# ADO Auditor

ADO Auditor checks an Azure DevOps organization for risky personal access tokens, SSH keys
and user permissions. You give it the name of the organization and a personal access token
that may read it. It reads the users, groups, entitlements and tokens through the Azure
DevOps REST API, applies its rules and shows the findings in the browser and as a PDF report.

**Status:** Maintained. IT Titans GmbH develops ADO Auditor and operates it at
https://ado-auditor.com. The released versions are on the
[releases page](https://github.com/IT-Titans/ado-auditor/releases).

## What it does and does not do

- Rules exist for personal access tokens, SSH keys and users. Groups and projects are not
  audited yet; their pages say "Coming soon".
- There are no user accounts. An audit is reached through its address, and its data is
  discarded after a limited time, 30 minutes in the default configuration.
- The token is used to create the audit. How to create one with the rights the audit needs,
  and how to revoke it afterwards, is described in the application under `/docs`.

## Run it locally

The backend is an ASP.NET Core application on .NET 10, the frontend a Nuxt 4 application.
Both start with Docker Compose:

```sh
cp .env.sample .env
docker compose up -d --build
```

The settings in `.env` are explained in `.env.sample`. The guides for working on the backend
and the frontend, the conventions and the release notes are in [docs/](docs/README.md).

## Licence

ADO Auditor is free software, published under the
[GNU Affero General Public License v3.0 or later](./LICENSE).

You may use, study, modify and redistribute it, including commercially. Two
obligations come with that:

- If you distribute it, modified or not, you pass on the same freedoms and make
  the source available.
- **If you run a modified version as a network service, you must offer its
  source code to the people using it** (AGPL section 13).

Using the hosted service at https://ado-auditor.com places no obligations on
you. The licence concerns those who redistribute the software or operate it
themselves.

### Commercial licence

IT Titans GmbH holds the copyright and is therefore not bound by the terms it
grants to others. Where the AGPL does not fit your situation, a separate
commercial licence is available: https://it-titans-gmbh.com/kontakt/

### Name and logo

"ADO Auditor" and our logo are marks of IT Titans GmbH and are not covered by
the AGPL. A fork needs a name of its own. See [NOTICE](./NOTICE).

### Contributing

Bug reports and pull requests are welcome. Please read
[CONTRIBUTING.md](./CONTRIBUTING.md) first; a first pull request needs a signed
[Contributor Licence Agreement](./CLA.md). Report security problems through
[SECURITY.md](./SECURITY.md), not the issue tracker.

### Warranty

None. The software is provided "as is"; see sections 15 to 17 of the LICENSE.
