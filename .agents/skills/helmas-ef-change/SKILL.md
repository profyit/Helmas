---
name: helmas-ef-change
description: Plan and implement Helmas EF Core model, migration, index, lookup or persistence-concurrency changes for SQL Server, standalone Backend SQLite or Agent SQLite. Use when schema or stored representation changes; not merely because a feature reads the database.
---

# Helmas EF model change

Read [AGENTS.md](../../../AGENTS.md), relevant
[error memory](../../../.github/memory/errors.md), the persistence/migration sections of
[.NET standards](../../../.github/knowledge/standards/dotnet-standards.md), and the affected table in
the [database guide](../../../docs/DATABASE.md). Follow the
[native migration instructions](../../../docs/APPLICATION_SETUP.md#native-development).

## Select the actual persistence owner

SQL Server belongs to Backend `AppDbContext` and independent Agent `SqlServerAgentDbContext`.
The Agent POC uses SQLite `AgentDbContext` and its existing `Persistence/Migrations` history.
The standalone POC Backend owns `SqliteAppDbContext` and separate `Persistence/SqliteMigrations`.
Inspect that context, entity/configuration, design-time factory, snapshot, existing migrations and
callers. Read provider/tool pins from the checked-in project files and
[tool manifest](../../../.config/dotnet-tools.json). Do not generate cross-store foreign keys or
assume a transaction spans the stores.

Check whether the change affects schema at all. Explicitly numbering an enum with unchanged values
does not justify a migration unless the EF model actually differs. For changed representations,
explain the conversion of existing values and preserve stable numeric membership. Inspect lookup
seeding, restricted FKs, filtered uniqueness and indexes together with the intended query.

## Generate the narrow migration

Use `dotnet tool restore` and standard `dotnet ef` commands with the owning `--project` from root.
Generate a migration only for the affected model, then review both migration and snapshot for
unexpected drops, lossy conversions, provider assumptions and changes to unrelated tables.
Do not edit applied migrations or reset a database to make startup succeed.

For each changed context, run the native model check against the current build:

```powershell
dotnet ef migrations has-pending-model-changes --context AppDbContext --project server/FieldEventManagement.Backend
dotnet ef migrations has-pending-model-changes --context SqliteAppDbContext --project server/FieldEventManagement.Backend
dotnet ef migrations has-pending-model-changes --context SqlServerAgentDbContext --project server/FieldEventManagement.Agent
dotnet ef migrations has-pending-model-changes --context AgentDbContext --project server/FieldEventManagement.Agent
```

Run only the commands for affected contexts. Supply design-time
settings through the existing factory/configuration mechanism, without printing credentials. Do
not introduce a fake connection string or disable encryption/trust checks to bypass initialization.

## Verify provider behavior and update the dictionary

Use the existing disposable SQL fixtures for SQL constraints/locking and isolated SQLite files for
SQLite migration/conversion behavior. Where the schema evolves existing data, exercise upgrade
from the prior schema with representative rows as well as a fresh database. Mocks or compilation
do not establish a provider invariant. Keep shared-stack outage tests separate from SQL suites.

Generating a migration is distinct from applying it to a shared/live store; use only the environment
and mutation scope already authorized. Report a data-loss or compatibility decision before dependent
implementation when it remains unresolved. Do not change shared credentials or volumes.

Update the database dictionary, affected table SVG and relationship/transaction diagrams. Return
the owning context, data-preservation behavior, actual provider/model checks and application limits.
