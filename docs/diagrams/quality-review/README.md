# Recovery and concurrency flows

Current application flows owned by [architecture](../../../ARCHITECTURE.md#concurrency-and-recovery-flows).
The architecture contains the editable Mermaid, source responsibilities and design boundaries.
Open an SVG for its full-size view. Titles, descriptions and reading guides explain current behavior.

| Diagram                                               | Reading guide                                                                                          |
| ----------------------------------------------------- | ------------------------------------------------------------------------------------------------------ |
| [Hosted storage recovery](sql-retry-exhaustion.svg)   | Outbox, push delivery and presence retain their polling boundaries during classified SQL failures.     |
| [Push binding coordination](push-enrollment-race.svg) | Enrollment and revocation coordinate through serializable SQL transactions.                            |
| [Reviewed command targets](dialog-version-race.svg)   | Assignment, reassignment, Close and Cancel retain the event identity and version reviewed by the user. |
| [Pending comment drafts](comment-draft-race.svg)      | A successful comment submission clears only an unchanged submitted draft.                              |

See the [diagram library](../README.md) for other application and engineering flows.
