# vNext

## What's Changed

- Development moved to GitHub. Pull requests are merged in the public repository, GitHub Actions checks them, and the deployment pipeline reads that repository. The pipeline stage that published one commit per release is gone with it (`docs/development/repository.md`)

## What's fixed

- Fixed the audit area building its sidebar twice on screens up to 768 px wide. The browser rendered the overlay while the server had sent the desktop sidebar, and Vue reported a hydration mismatch on every page load
