---
name: create-aero-crm-module
description: Create or extend an AeroCRM feature module that integrates with the AeroCMS application server and persists CRM documents through AeroDB.Sable.
---

# Create an AeroCRM module

Read the repository's `AGENTS.md` and inspect the selected AeroCMS revision. Use its host catalog and a nearby module with comparable entry points as the integration examples.

1. Locate reusable Aero and AeroCMS services, contracts, and UI. Check what the relevant upstream modules actually implement.
2. Keep CRM-specific components, services, and document types in AeroCRM. Follow the host's explicit module catalog and source-generated registration where applicable. Use the chosen module shape for the selected host and UI stack.
3. Reuse the host's service registration, authentication policies, and request scope. Protect each CRM route or endpoint with the relevant policy and scope its reads and writes to the authorized records.
4. For persistent entities, use the selected Sable mapping and identifier conventions. Verify document mappings, indexes, session lifetime, and transaction boundaries for the operations the module exposes.
5. Verify module discovery through the real host. Exercise an authorized operation, its persisted outcome, and a denied request when the feature introduces an authorization boundary.

For source composition, inspect Aero and Sable through AeroCMS's pinned dependencies. For packages, inspect the source corresponding to the resolved versions.
