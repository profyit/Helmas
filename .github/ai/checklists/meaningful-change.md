# Meaningful-change checklist

- Confirm scope and preserve user changes. Read the relevant standards and
  applicable error-memory lessons.
- Review responsibilities, dependency direction, duplicated knowledge and
  literal/configuration ownership against clean-code standards.
- Check affected contracts, validation, authorization, secrets and public errors.
- Review cancellation, concurrency, retry, idempotency, transaction and recovery
  semantics where the change affects durable work.
- Run the smallest sufficient checks. Use real providers/live paths when those
  behaviors are part of the acceptance claim; do not weaken tests to hide bugs.
- Review the diff and changed documentation links. Update canonical guidance when
  behavior changes and the monthly changelog for substantive changes.
- Record only confirmed significant reusable causes in error memory.
- Report actual verification and limitations, keeping planned/implemented/verified
  status distinct. Commit or stage only when authorized.
