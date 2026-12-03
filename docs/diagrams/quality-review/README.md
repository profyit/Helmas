# Open quality findings and failure interleavings

Styled SVGs for [docs/QUALITY_REVIEW.md](../../../docs/QUALITY_REVIEW.md). The linked documents own
the editable Mermaid source, behavior descriptions and evidence limitations. Each image contains a
title, reading guide and accessible description. Open the SVG for a full-size view.

See the [diagram library](../README.md) for other groups. Exports use Mermaid CLI 12.2.0 and the
same self-contained SVG framing as the architecture diagrams. These illustrations add no runtime
implementation or new acceptance evidence.

| Diagram                                                        | Reading guide                                                                                                                                                                                                             |
| -------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [QR-01 / SQL retry exhaustion](sql-retry-exhaustion.svg)       | This is the recorded unresolved source-derived path. Catch filters cover SqlException and DbUpdateException, but not retry exhaustion. A sustained live-outage regression is still required before claiming recovery.     |
| [QR-02 / Enrollment and logout race](push-enrollment-race.svg) | Session B may enroll after session A checks eligibility but before A disables the endpoint. A real relational concurrency regression and atomic coordination are still required. No new provider reproduction is claimed. |
| [QR-03 / Dialog confirmation race](dialog-version-race.svg)    | The handler reads the target and expected version after the dialog resolves. It can submit a newer version than the user reviewed. Capturing the original target and lifecycle regression coverage remain pending.        |
| [QR-04 / Comment draft reset race](comment-draft-race.svg)     | The textarea remains editable during the command. Success unconditionally clears the Signal Forms model, including later edits. Draft-preservation behavior and a deferred-result DOM regression remain pending.          |
