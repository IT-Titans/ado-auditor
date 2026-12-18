# Backend Development

> The backend does not need the [local docker environment](./docker.md). That one runs both applications in containers; this guide runs the backend from the solution.

Open the [AdoExport.Api](../../backend/AdoExport.Api.sln) solution.

The application checks every setting it binds when it starts. A missing or invalid value stops the start with an `OptionsValidationException` that names the settings class; the cases are in `StartupValidationTests`. `appsettings.json` leaves the connection string of Azure Communication Services and the five mail receivers empty, so they have to come from somewhere else: environment variables with the names from `.env.sample`, or a file `appsettings.Development.json` next to `appsettings.json`, which Git ignores.

Run the application in `Debug` or `Release` mode.

The browser opens automatically pointing to the Scalar api definition.

The application answers on plain HTTP and never redirects to HTTPS. In the container, TLS ends at the hosting platform in front of it. The `https` launch profile therefore serves both of its addresses as they are.

The rules in `AdoExport.Auditing` work on the types of `AdoExport.Auditing.Model` and do not reference the client. `AuditDataMapper` in `AdoExport.Api` maps the answers of the client to them; a new member that a rule needs goes into the model and the mapper, see [ADR 4](../adr/0004-domain-model-between-client-and-rules.md). No file under `backend/src` may contain `#nullable disable`.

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

A warning is an error in the build of the backend, and so is a finding of the IDE rules that the root [`.editorconfig`](../../.editorconfig) sets to `warning` (`EnforceCodeStyleInBuild`). NuGet audit warnings (`NU1900` to `NU1904`) stay warnings. The pull request also checks that every file is formatted as the `.editorconfig` asks. Before you commit, from the root of the repository:

```sh
dotnet format backend/AdoExport.Api.sln
```

The check of the pull request is the same command with `--verify-no-changes`, which fails and lists the files instead of changing them:

```sh
dotnet format backend/AdoExport.Api.sln --verify-no-changes
```

Inside the image build of `backend/Dockerfile` the `.editorconfig` is not available, because the build context is `backend/`. The image therefore enforces warnings as errors but not the style rules; the pull request is the stricter check.

Both pipelines run the tests in the time zone `Pacific/Auckland`, which is twelve or thirteen hours ahead of UTC. A test that passes on your machine and fails there usually reads the local time where it means UTC; set `TZ=Pacific/Auckland` (Linux, macOS) to see it locally.

[Architecture](../architecture.md) describes how the parts of the backend work together during an audit.
