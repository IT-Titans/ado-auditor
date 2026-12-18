# ADO Auditor documentation

## Architecture

How the system works: the flow of an audit, what is stored where and for how long, and the
trust boundaries. See [Architecture](./architecture.md)

## Decision records

Why the system is built the way it is. See the [decision records](./adr/README.md)

## Operations

Where to look when the running service misbehaves, what is recorded and what never is.

- [Telemetry](./operations/telemetry.md): traces and metrics of the backend, and how to
  switch the audit metrics mail and the error report mail off
- [Errors of the frontend](./operations/frontend-errors.md): the error lines and the access
  log of the Nuxt server, and error reports from browsers

## Release Notes

See all [release notes](./releases/index.md)

## Development

See information about the [Development](./development/index.md)

