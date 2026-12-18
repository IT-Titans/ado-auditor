# Backend Development

> The backend does not need the [local docker environment](./docker.md). That one runs both applications in containers; this guide runs the backend from the solution.

Open the [AdoExport.Api](../../backend/AdoExport.Api.sln) solution.

The application checks its settings when it starts and stops if one is missing. `appsettings.json` leaves the connection string of Azure Communication Services and the five mail receivers empty, so they have to come from somewhere else: environment variables with the names from `.env.sample`, or a file `appsettings.Development.json` next to `appsettings.json`, which Git ignores.

Run the application in `Debug` or `Release` mode.

The browser opens automatically pointing to the Scalar api definition.

## Checks

A pull request runs the tests of the solution and requires 90 % line coverage, in total and for each assembly (job `Backend` in [`ci.yml`](../../.github/workflows/ci.yml)). To run the tests on your machine, from the root of the repository:

```sh
dotnet test backend/AdoExport.Api.sln
```

[Architecture](../architecture.md) describes how the parts of the backend work together during an audit.
