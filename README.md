# ADO Auditor

ADO Auditor checks an Azure DevOps organisation for risky personal access tokens, SSH keys
and user permissions. It is made for developers and organisations who want to check the
security of their own Azure DevOps organisation. You give it the name of the organisation and
a personal access token that may read it. It reads the users, groups, entitlements and tokens
through the Azure DevOps REST API, applies its rules and shows the findings in the browser and
as a PDF report.

**Status:** Maintained. IT Titans GmbH develops ADO Auditor in this repository and operates it
at https://ado-auditor.com. The branch `main` holds the released version, which is the one the
hosted service runs, and `dev` holds the current work; see
[Where the code lives](docs/development/repository.md). The released versions are on the
[releases page](https://github.com/IT-Titans/ado-auditor/releases), what changed in each of
them is in the [release notes](docs/releases/index.md).

## What it does and does not do

- Rules exist for personal access tokens, SSH keys and users. Groups and projects are not
  audited yet; their pages say "Coming soon".
- There are no user accounts. An audit is reached through its address, and its data is
  discarded after a limited time, 30 minutes in the default configuration.
- The token is used to create the audit and is not kept afterwards. How to create one with
  the rights the audit needs, and how to revoke it afterwards, is described in the application
  under `/docs`.
- Nothing is written to a database. The data of an audit is held in the memory of the backend,
  so a restart of the backend ends every audit.

How an audit runs, what is held where and for how long, and why it is built this way is
described in [Architecture](docs/architecture.md) and in the
[decision records](docs/adr/README.md).

## Run it locally

The backend is an ASP.NET Core application on .NET 10, the frontend a Nuxt 4 application.
Both start with Docker Compose:

```sh
cp .env.sample .env
# fill in the empty values named below, then:
docker compose up -d --build
```

`.env.sample` explains the settings. Six of them are empty there and have to be filled in,
otherwise Compose refuses to start: `AZURECOMMUNICATIONSERVICE__CONNECTIONSTRING` and the five
mail addresses ending in `__RECEIVER`. After the start the frontend answers at
http://localhost:8081 and the API at http://localhost:8080.

Before every audit the backend sends a mail with the consent of the user and stops when that
mail cannot be sent. Running an audit locally therefore needs the connection string of an
Azure Communication Services resource that works, not a placeholder.

## Documentation

- [Architecture](docs/architecture.md): the flow of an audit, what is stored where and for how
  long, the trust boundaries
- [Decision records](docs/adr/README.md): no user accounts, storage in process memory only,
  the licence model
- [Development](docs/development/index.md): the local Docker environment, the guides for
  backend and frontend, conventions, releases, where the code lives
- [Release notes](docs/releases/index.md)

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
