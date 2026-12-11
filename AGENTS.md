# AeroCRM project guidelines

## Product and platform

- AeroCRM is a browser-based CRM. Keep CRM workflows and product code in this repository.
- Use Aero shared libraries and AeroCMS libraries and application-server infrastructure. For a CRM-owned host, compose AeroCMS through its public hosting facade, `Aero.Cms.Web.Bootstrap` (`Aero.Cms.AspNetCore` when packaged), which uses `Aero.AppServer`. Inspect the selected host catalog and startup pipeline before changing routes, services, or authentication.
- Use AeroDB.Sable over SurrealDB for CRM persistence. Use `IDocumentStore` and `IDocumentSession` for document access, and follow the selected stack's configuration, identity, and transaction conventions. Keep authorization and data scope intact from the web request through the persistence boundary.
- Check the selected AeroCMS revision for reusable modules and contracts before implementing CRM behavior. Confirm that a module implements the needed behavior before depending on it.

## Dependencies

- For source builds, prefer a pinned AeroCMS submodule using its own pinned `AeroCMS/Aero` and `AeroCMS/AeroDB` submodules. AeroCMS already references those paths. Keep one Aero/Sable dependency graph across the host and CRM. For package builds, use compatible published versions of the same libraries.
- Inspect dependency source at the selected revision. Treat changes to upstream repositories and dependencies as separate work from an AeroCRM feature.
- Keep credentials, customer records, and environment-specific settings out of source and verification artifacts.

## Engineering workflow

- Trace the existing hosting, authorization, and persistence paths before crossing a platform boundary. Keep CRM rules independently testable and use the shared Aero abstractions where they fit.
- Verify CRM changes at the relevant boundary. For persistence, use an isolated SurrealDB/Sable test store and verify a fresh session can read the saved records. For user-facing changes, exercise the affected browser flow and check access control where it applies.
- Use [aero-crm-engineering-workflow](.agents/skills/aero-crm-engineering-workflow/SKILL.md) for changes spanning the host, UI, or persistence. Use [create-aero-crm-module](.agents/skills/create-aero-crm-module/SKILL.md) for new CRM modules integrated with AeroCMS. OpenCode profiles are in [.opencode/agents](.opencode/agents).
- Commit or publish only when explicitly requested.

## Documentation sources

- Use the Microsoft Learn MCP server (`mslearn`) first for .NET, C#, F#, VB.NET, ASP.NET Core, Blazor, and Razor questions.
- When Microsoft Learn is unsuitable, use Context7 for current library, framework, SDK, API, CLI, or cloud-service documentation. Resolve the official name with `npx ctx7@latest library <name> "<question>"` unless the user provides a Context7 ID, then use `npx ctx7@latest docs <libraryId> "<question>"`. Use a version-specific ID when needed and omit sensitive information from queries.
- Use at most three Context7 commands per question. If the quota is exhausted, report it and suggest `npx ctx7@latest login` or configuring `CONTEXT7_API_KEY`.

The engineering workflow and module guidance are adapted from AeroCMS. The OpenCode roles draw on AeroCMS and ContractorAI. The persistence guidance draws on AeroDB and AeroCMS.
