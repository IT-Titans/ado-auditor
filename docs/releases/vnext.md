# vNext

## What's Changed

- The audit no longer reads the fields `token`, `alternateToken`, `publicData` and `claims` from the session token responses of Azure DevOps. No rule and no report used them, and the audit data can no longer hold them
- The organization name in the audit form is now checked against the rules Azure DevOps sets for organization names: letters A-Z, digits and hyphens, starting and ending with a letter or digit, up to 49 characters. A name with other characters, such as a slash or a space, is refused with a message that lists what is allowed
- The frontend container now runs as an unprivileged user instead of root, and its image is built from the frozen lockfile, so a build cannot pick up other package versions than the ones tested
- An audit now ends with a clear message when Azure DevOps answers with its sign-in page or does not answer in time. Before, both ended in a generic server error. A sign-in page is reported as a token that was not accepted, a missing answer as a timeout
- A cancelled audit now stops sending requests to Azure DevOps. Before, requests already queued kept going after the browser had gone
- When Azure DevOps answers 429 (too many requests), the service waits for the time it names in `Retry-After` and tries again, up to three times and 40 seconds in total. If Azure DevOps keeps throttling, or asks for a wait longer than 20 seconds, the audit ends with HTTP 503 and a `Retry-After` header
- One audit now sends at most four requests to Azure DevOps at a time, instead of as many as the server has processor cores. The new settings `ADOAPI__MAXDEGREEOFPARALLELISM`, `ADOAPI__MAXRETRIES`, `ADOAPI__RETRYBASEDELAY`, `ADOAPI__MAXRETRYDELAY` and `ADOAPI__MAXTOTALRETRYWAIT` change this; `.env.sample` explains them
