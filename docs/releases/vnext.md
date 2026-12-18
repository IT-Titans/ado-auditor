# vNext

## What's Changed

- The audit no longer reads the fields `token`, `alternateToken`, `publicData` and `claims` from the session token responses of Azure DevOps. No rule and no report used them, and the audit data can no longer hold them
