---
name: helmas-api-contract
description: Change a Helmas Backend REST/OpenAPI contract and regenerate its Angular SDK consistently. Use for API fields, numeric enums, request or response shapes, and generated-client drift; not for database-only or styling changes.
---

# Helmas API contract change

Read [AGENTS.md](../../../AGENTS.md), relevant
[error memory](../../../.github/memory/errors.md), then the contract sections of the
[.NET](../../../.github/knowledge/standards/dotnet-standards.md) and
[Angular](../../../.github/knowledge/standards/angular-standards.md) standards. The
[generation instructions](../../../docs/APPLICATION_SETUP.md#verification) own the executable procedure.

## Trace the change across owners

Identify the owning endpoint/service and its actual client callers. Read Backend JSON/OpenAPI
registration, the [public snapshot](../../../server/contracts/backend-openapi.json),
[generator configuration](../../../client/openapi-generator-config.json) and the affected generated
models/services. Read pins from the current manifests; do not substitute generator defaults or
upgrade dependencies to repair a contract mismatch.

Keep persisted/public classifications numeric with stable explicit enum values. A display-wording
change belongs in client label mappings. Check nullability, numbers, timestamps, unknown enum values,
validation errors and authorization as actual wire behavior. If persistence also changes, inspect
its EF model/migration boundary; a contract-only change does not itself require a migration.

## Implement and regenerate

For an authorized implementation, change the owning Backend types/serialization/validation first.
Use existing emitted-host contract tests to inspect the resulting schema. Export OpenAPI from a
host serving the changed build at the configured trusted endpoint; do not overwrite the snapshot
from an unrelated or stale running container. Use the root guide's native export command.

From repository root, regenerate through the existing command:

```powershell
npm run generate:api --prefix client
```

The separate Compose generator and its pinned image own generation. Use the guide's host UID/GID
settings on Linux. Do not hand-edit generated files, duplicate DTOs or introduce templates/wrappers
to hide a type error. Update application callers and label mappings against the generated contracts.
If the request is review-only, report drift and the correction without regenerating tracked files.

## Verify the emitted contract and consumer

Run affected host/serialization tests and Angular lint/typecheck plus relevant consumer tests; use
the standard client verification gate when the generated surface changes broadly. Regenerate again
when checking determinism and compare the generated diff. Confirm that unexpected schema changes
are explained by source, not a different running host. Consult
[CI](../../../.github/workflows/ci.yml) for the existing drift check.

Update current API explanations and relevant diagrams. Return the contract change, compatibility
impact, generation/check outcomes and any unverified live path; keep run history in its record.
