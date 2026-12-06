# Assignment decisions and future work

Submission companion for **מטלת בית מפתח תוכנה רמה ד — Field Event Management System**.
The assignment requires reasoned architecture choices, Agent alternatives, and a theoretical offline
bonus covering local data, synchronization and conflicts. It does not require implementing that bonus.

| Document                                                   | Purpose and status                                                                                                        |
| ---------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------- |
| [Architecture decisions](ARCHITECTURE_DECISIONS.md)        | Explains implemented choices, alternatives and trade-offs. The two alternative Agent diagrams are conceptual comparisons. |
| [Offline technician bonus](OFFLINE_TECHNICIAN_PROPOSAL.md) | Short technical proposal: stack, rationale, data and replay/conflict flow. **Not implemented.**                           |

The [main architecture](../ARCHITECTURE.md) owns current runtime behavior; the
[setup guide](../APPLICATION_SETUP.md) owns run instructions. This folder contains curated assignment
rationale and clearly labelled proposals. Detailed execution plans, task checklists and run logs
remain outside it; verification evidence belongs in [quality review](../QUALITY_REVIEW.md).
