/**
 * What Azure DevOps allows as the name of an organization: only letters of the English alphabet, a letter or
 * number at the start and at the end, letters, numbers or hyphens in between, under 50 characters.
 *
 * Source: https://learn.microsoft.com/en-us/azure/devops/organizations/settings/naming-restrictions
 * (section "Organization names", read on 18.12.2026).
 *
 * The characters are spelled out so that no locale or Unicode class widens them. Without the `m` flag, `$` only
 * matches at the very end of the input, so a trailing line feed is rejected. The backend checks the same
 * pattern in `OrganizationNameAttribute`.
 */
export const ORGANIZATION_NAME_PATTERN = /^[A-Za-z0-9](?:[A-Za-z0-9-]{0,47}[A-Za-z0-9])?$/;

export const ORGANIZATION_NAME_MESSAGE =
  "Organization Name may only contain the letters A-Z, digits and hyphens, must start and end with a letter or digit, and can have up to 49 characters.";
