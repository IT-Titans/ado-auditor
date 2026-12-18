# ADO Auditor frontend

The Nuxt 4 application of ADO Auditor: the pages of the site, the audit form and the result
pages, and the server routes that forward every call under `/api/` to the backend.

How to set it up, run it and test it is described in
[Frontend Development](../docs/development/frontend.md). How it works together with the
backend during an audit is described in [Architecture](../docs/architecture.md).

```bash
pnpm install
pnpm dev                     # development server on http://localhost:3000
pnpm lint
pnpm typecheck
pnpm vitest run --coverage   # the tests, with the coverage gate
```
