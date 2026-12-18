# vNext

## What's Changed

- The audit no longer reads the fields `token`, `alternateToken`, `publicData` and `claims` from the session token responses of Azure DevOps. No rule and no report used them, and the audit data can no longer hold them
- The organization name in the audit form is now checked against the rules Azure DevOps sets for organization names: letters A-Z, digits and hyphens, starting and ending with a letter or digit, up to 49 characters. A name with other characters, such as a slash or a space, is refused with a message that lists what is allowed
- The frontend container now runs as an unprivileged user instead of root, and its image is built from the frozen lockfile, so a build cannot pick up other package versions than the ones tested
- An audit now ends with a clear message when Azure DevOps answers with its sign-in page or does not answer in time. Before, both ended in a generic server error. A sign-in page is reported as a token that was not accepted, a missing answer as a timeout
