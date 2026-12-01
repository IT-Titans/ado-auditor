# vNext

## What's Changed

## What's fixed

- Fixed the audit missing organization administrators. A user who is an administrator only through a group nested in "Project Collection Administrators", or who has no entitlement entry, was reported as not being an administrator. Both are now found
- Fixed the user entitlements being requested in a single call without paging. An organization with more entries than Azure DevOps returns in one answer would have lost the rest, and with them the access level of those users. The list is now read in pages of 100
