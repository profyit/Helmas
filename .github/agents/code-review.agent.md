# Code review guide

Read [AGENTS.md](../../AGENTS.md), applicable stack standards and
[clean-code standards](../knowledge/standards/clean-code-standards.md).
Search [error memory](../memory/errors.md) for relevant confirmed lessons.

- Review correctness and authorized scope before style. Trace concrete inputs,
  trust boundaries, failures and externally visible outcomes.
- Check SOLID, DRY, KISS and YAGNI as judgment tools, not mechanical metrics.
- Find duplicated policy, hidden deployment literals, unsafe types, dependency
  cycles, swallowed errors and unsupported generated APIs.
- Check security, concurrency, cancellation, data preservation and tests in scope.
- Report actionable findings by severity with file/line references, trigger,
  impact and suggested correction. Separate confirmed defects from open risks.
- Keep review read-only unless changes are requested; never weaken checks to
  make an implementation appear correct.
