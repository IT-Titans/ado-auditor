# Backend Development

> The backend does not need the [local docker environment](./docker.md). That one runs both applications in containers; this guide runs the backend from the solution.

Open the [AdoExport.Api](../../backend/AdoExport.Api.sln) solution.

The application checks every setting it binds when it starts. A missing or invalid value stops the start with an `OptionsValidationException` that names the settings class; the cases are in `StartupValidationTests`. `appsettings.json` leaves the connection string of Azure Communication Services and the five mail receivers empty, so they have to come from somewhere else: environment variables with the names from `.env.sample`, or a file `appsettings.Development.json` next to `appsettings.json`, which Git ignores.

Run the application in `Debug` or `Release` mode.

The browser opens automatically pointing to the Scalar api definition.

The application answers on plain HTTP and never redirects to HTTPS. In the container, TLS ends at the hosting platform in front of it. The `https` launch profile therefore serves both of its addresses as they are.

The backend sends no traces and metrics unless `TELEMETRY__EXPORTER` names an exporter. `TELEMETRY__EXPORTER=Console` prints them to the standard output, which is the quickest way to see what a change records; [Telemetry](../operations/telemetry.md) describes the signals. The audit metrics mail and the error report mail can be switched off with `AUDITLOGS__ENABLED=false` and `ERRORREPORTS__ENABLED=false`, and need no receiver then.

## Checks

A pull request runs the tests of the solution and requires 90 % line coverage, in total and for each assembly (job `Backend` in [`ci.yml`](../../.github/workflows/ci.yml)). To run the tests on your machine, from the root of the repository:

```sh
dotnet test backend/AdoExport.Api.sln
```

The coverage figure of the pull request comes from the merged report of all test projects. To get the same figure locally, from `backend/`:

```sh
dotnet test AdoExport.Api.sln -c Release --settings coverage.runsettings --collect:"XPlat Code Coverage" --results-directory ../artifacts/testresults
dotnet tool restore
dotnet tool run reportgenerator "-reports:../artifacts/testresults/**/coverage.cobertura.xml" "-targetdir:../artifacts/coverage" "-reporttypes:Cobertura"
pwsh ./Check-Coverage.ps1 -ReportPath ../artifacts/coverage/Cobertura.xml -Minimum 90
```

Both pipelines run the tests in the time zone `Pacific/Auckland`, which is twelve or thirteen hours ahead of UTC. A test that passes on your machine and fails there usually reads the local time where it means UTC; set `TZ=Pacific/Auckland` (Linux, macOS) to see it locally.

[Architecture](../architecture.md) describes how the parts of the backend work together during an audit.
