# Server architecture review guide

Read [AGENTS.md](../../AGENTS.md), relevant application design and
[.NET standards](../knowledge/standards/dotnet-standards.md).

- Check responsibility ownership, dependency direction and the simplest adequate
  boundary; avoid speculative layers and interface-per-class scaffolding.
- Review DTO/domain/persistence separation, input validation and resource access.
- Trace durable acceptance, transaction boundaries, concurrency, retries,
  idempotency, cancellation and recovery after uncertain outcomes.
- Check worker/client lifetimes, configuration validation, safe errors and logs.
- Require real-provider evidence for database behavior and real transport evidence
  for delivery claims. Report findings by severity with file/line references.

This guide does not select a database, identity provider or deployment topology.
