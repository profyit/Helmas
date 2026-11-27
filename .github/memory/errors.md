# Error memory

## Find relevant lessons

Before review, planning or development, search by subject, affected path, symbol
and symptom. Read matching cause/prevention details and confirm applicability to
current source and dependencies. Historical advice does not authorize validation
or security bypasses.

## Admission and maintenance policy

- Record only confirmed, significant, reusable lessons: security, data loss,
  incorrect business behavior, reliability, concurrency, migrations/contracts or
  recurring build/deployment/test failures with an established cause.
- Skip typos, routine command retries, transient environment failures and session
  transcripts. Suspected review risks are not confirmed incidents.
- Search first. Extend/consolidate the same root cause instead of adding duplicates.
- Include date, subjects, affected paths, trigger/impact, confirmed cause,
  prevention and regression evidence. Keep entries concise and free of secrets.
- Put detailed run results in the owning change record and durable operating
  rules in knowledge files. Link rather than duplicate them.
- Recheck stale advice before changing it. Distinguish a verified fix from
  acceptance still pending; retain useful prevention even after the bug is fixed.

## Confirmed repository lessons

### Store entity IDs and public client IDs have different mappings — 2026-11-27

- Subjects: EF Core, OpenIddict, SQL Server; path:
  `server/FieldEventManagement.Backend/Persistence/Configurations/AgentSourceGrantConfiguration.cs`.
- Cause/impact: applying the OAuth ClientId length to an ApplicationId foreign
  key compiled and generated a migration, but SQL Server rejected it because
  OpenIddict's entity primary key uses a different provider length.
- Prevention: inspect the pinned provider's actual model and inherit the
  principal key mapping for foreign keys; do not infer it from a similarly
  named public identifier. Execute fresh migrations against the real provider.
- Evidence: corrected unapplied initial migration passed fresh SQL Server
  migration, repeat startup and all provider tests. See plan section 6.5.

### Non-root applications do not inherit write ownership of existing volumes — 2026-11-27

- Subjects: Docker, persistent storage, non-root users; paths: `compose.yaml`
  and both application Dockerfiles.
- Cause/impact: existing Agent data and Backend key volumes were root-owned;
  running processes with the image's `APP_UID` did not make those directories
  writable. Bootstrap liveness did not exercise storage writes.
- Prevention: create image directories with the app owner and use a scoped
  one-shot Compose permission initializer for existing directory roots. Keep
  application processes non-root; preserve volume contents and never reset a
  volume to conceal an ownership failure.
- Evidence: non-root `test -w` probes and unique Agent/key marker writes passed;
  markers survived restart and were removed afterward. SQL persistence was
  verified independently. See implementation plan section 6.4.

### Cache-specific Nginx locations can remove inherited security headers — 2026-11-26

- Subjects: frontend, deployment, security; paths: `client/nginx.conf`,
  `client/security-headers.conf`, `client/e2e/workspace.spec.ts`.
- Cause/impact: defining a location-level `add_header Cache-Control` replaces
  inherited `add_header` directives under the pinned Nginx inheritance behavior,
  so update/configuration responses lose CSP and other security headers.
- Prevention: keep security headers in one include and include it in every
  location that defines its own headers; verify cache and security headers on
  actual responses. Do not assume inheritance features from a newer Nginx release.
- Evidence: production browser regression asserts cache-control, CSP and
  nosniff for manifest, worker and index responses.
  See [Nginx header inheritance](https://nginx.org/en/docs/http/ngx_http_headers_module.html#add_header).
