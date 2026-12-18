# vNext

## What's Changed

- A token whose owner cannot be found no longer breaks the PDF report. The report lists it with the owner "Unknown", and the detail page of the token in the app shows "No Data" instead of an empty link to a user page that does not exist
- The PDF report is now downloaded under a name that is valid on every system and says what it holds: `Security Audit <organization> yyyy-MM-dd_HHmm.pdf`, with the creation time of the audit in UTC. Before, the app named the file after the time of the download with a colon in it, which browsers had to replace, and the name the report endpoint sent was the document title, with colons and, depending on the language of the server, slashes
- Times in the PDF report and in the dates the service returns to the app are now UTC, and the report prints them as `yyyy-MM-dd HH:mm UTC` whatever the language of the server is. Before, the report printed the local time of the server in the language of the server, and the app received a local server time marked as UTC when the server did not run in UTC
- The documentation now describes how the system works: `docs/architecture.md` with the flow of an audit, what is stored where and for how long and the trust boundaries, and decision records under `docs/adr/` for running without user accounts, for keeping the data in process memory only and for the licence model. The README and the guides for Docker and the backend name the settings a local start needs
- The local Compose setup now passes the rate limit settings and the two redirect settings from `.env` on to the containers. Before, `.env.sample` described them, but changing them had no effect
- The backend now answers `GET /healthz` for the health check of a hosting platform. It needs neither the cache, nor mail, nor Azure DevOps, and it is not counted by the rate limiter
- `GET /api/version` reports the version and the commit an image was built from, on the backend and, together with the answer of the backend, on the frontend. The frontend has its own `GET /healthz` as well. The commit comes in as the build argument `ADOAUDITOR_SOURCE_COMMIT`
- The footer of the PDF report now shows the version of ADO Auditor that produced it
