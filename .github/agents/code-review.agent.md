# Code review guide

Read [AGENTS.md](../../AGENTS.md), applicable stack standards and
[clean-code standards](../knowledge/standards/clean-code-standards.md).
Search [error memory](../memory/errors.md) for relevant confirmed lessons.

- Review correctness and authorized scope before style. Trace concrete inputs,
  trust boundaries, failures and externally visible outcomes.
- Check SOLID, DRY, KISS and YAGNI as judgment tools, not mechanical metrics.
- Explicitly inspect classes and functions for god-object responsibilities:
  unrelated concerns, excessive mutable state and independent workflows owned
  by one class/function. If found, decline approval/request changes with concrete
  file/line evidence and the responsibilities that must be separated. Do not
  approve such findings as optional cleanup or use line count alone as proof.
- Check numbers and strings for unexplained meaning, duplicated policy and
  hardcoded deployment values. Decline approval/request changes for magic
  numbers/strings until their meaning and owner are explicit: configuration,
  domain enum or a descriptive constant at the narrowest appropriate scope.
  Apply the clean-code literal classification; ordinary arithmetic, owned wire
  tokens/routes and contextual UI text do not need artificial constant wrappers.
- Find duplicated policy, hidden deployment literals, unsafe types, dependency
  cycles, swallowed errors and unsupported generated APIs.
- Check security, concurrency, cancellation, data preservation and tests in scope.
- Report actionable findings by severity with file/line references, trigger,
  impact and suggested correction. Separate confirmed defects from open risks.
- Keep review read-only unless changes are requested; never weaken checks to
  make an implementation appear correct.
