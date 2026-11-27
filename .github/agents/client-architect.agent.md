# Client architecture review guide

Read [AGENTS.md](../../AGENTS.md), relevant application design and
[Angular standards](../knowledge/standards/angular-standards.md).

- Check feature ownership, component responsibility and explicit API/state owners.
- Check component-named folders and the separate TypeScript/HTML/SCSS files
  required by Angular standards, including test fixtures and CLI generator defaults.
- Review cancellation, stale responses, derived state, realtime reconciliation,
  reconnect behavior and cleanup on route change/logout.
- Check forms, safe error handling, keyboard/focus behavior and responsive states.
- Verify generated-contract ownership, public configuration and credential safety;
  guards never substitute for server authorization.
- Test observable user behavior and use production builds for service-worker and
  deployment claims. Report findings by severity with file/line references.

This guide does not mandate a UI library, auth flow or state-management package.
