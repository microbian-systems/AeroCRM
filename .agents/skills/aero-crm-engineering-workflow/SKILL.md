---
name: aero-crm-engineering-workflow
description: Trace, implement, and verify AeroCRM changes that span web workflows, AeroCMS hosting, Aero shared services, or AeroDB.Sable persistence.
---

# AeroCRM engineering workflow

Read the repository's `AGENTS.md`. Establish the requested user journey or behavior and its acceptance criteria. Use the actual checkout to identify the host entry point, AeroCMS module or route, CRM service, and Sable document/session involved.

1. Identify which behavior is already implemented by Aero or AeroCMS at the selected revision. Check the module catalog and the host's ownership of routing, authentication, and configuration.
2. Plan the smallest change in AeroCRM. Identify relevant permissions and data scope, and account for existing records, partial failures, and retries when the operation writes data.
3. Implement along existing boundaries. If delegation is authorized, assign bounded work and use separate worktrees for concurrent writers.
4. Verify the affected entry point. For writes, read back the result using an isolated Sable store and a fresh session. For browser changes, exercise the user journey with the intended role and verify persisted state when relevant.
5. Review the actual diff for platform duplication, authorization or data-scope regressions, and test gaps. Report the result and any verification limits.
