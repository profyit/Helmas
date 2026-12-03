# Diagram library

This library contains 92 standalone SVG illustrations, grouped by documentation owner. Diagrams
embedded in Markdown link to their full-size SVG and retain the editable Mermaid source in an
expandable block. Change the owning Mermaid and its matching SVG together; an illustration is not an
independent behavior contract. Database table cards are native SVG dictionaries; flow and
relationship diagrams retain Mermaid source.

| Group                                                                       | SVGs | Coverage                                                                                                                            |
| --------------------------------------------------------------------------- | ---: | ----------------------------------------------------------------------------------------------------------------------------------- |
| [System architecture](architecture/README.md)                               |   22 | Components, trust boundaries, Agent alternatives, lifecycle, data model, identity, notification recovery and future offline design. |
| [Setup, intake and operational demos](operations/README.md)                 |    4 | Stack startup, durable source intake, push and a reproducible business demo.                                                        |
| [Angular development and data flows](client/README.md)                      |    3 | Feature orchestration, server-page versus local-filter boundaries and worker deployment.                                            |
| [Implementation status and evidence boundaries](implementation/README.md)   |    1 | Current-source review and preservation of dated acceptance records.                                                                 |
| [Open quality findings and failure interleavings](quality-review/README.md) |    4 | Source-derived interleavings for the four still-open findings.                                                                      |
| [Repository engineering and review workflows](guidance/README.md)           |   11 | Engineering processes and review workflows, separate from application runtime.                                                      |
| [Database tables and persistence flows](database/README.md)                 |   47 | Eight ownership/transaction/relationship diagrams and complete field cards for 39 mapped tables.                                    |

## Reading the illustrations

Titles name the flow; the reading guide explains its important boundary. Captions label current
design, conceptual alternatives, future work, open findings or engineering guidance. Future and
rejected diagrams do not imply implemented features. Review diagrams describe an engineering process
rather than an app endpoint or runtime dependency.

SVGs use a white/light canvas, readable system fonts, consistent colors, native SVG text and
accessible title/description metadata. They contain no scripts, external fonts or remote assets. The
Mermaid-based exports use the official
[Mermaid CLI](https://github.com/mermaid-js/mermaid-cli) 12.2.0; offline design/technical companions
use crafted native SVG layouts. Illustrations are inspected in Edge. Source,
compile, integration, provider and manual delivery evidence remain distinct in
[the implementation record](../../IMPLEMENTATION_PLAN.md).
