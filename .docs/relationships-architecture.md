# AeroCRM relationships and ContractorAI integration

The home view helps a person decide who to follow up with and what happened last. Start with people, organizations, a relationship timeline, notes, and follow-ups. Add opportunities, import, and reporting once the contact workflow is in use.

## Shared module and host boundaries

- AeroCRM owns the contact and activity rules, application services, Sable records, and standalone Astro application. Its F# host composes the public AeroCMS hosting facade for the setup wizard, manager, member invitation/activation, sign-in and session handling. The host uses Aero's shared Serilog setup for operational logs.
- ContractorAI will consume the shared CRM projects from a pinned AeroCRM revision and use its existing AeroCMS host and tenant database. The reusable projects should resolve Sable from that host's selected AeroCMS source graph. Avoid a second host, identity store, or independent AeroDB version when embedding. ContractorAI owns the government-contracting views and event adapters.
- The connected Astro workspace uses same-origin endpoints under `/crm/api`. AeroCMS authenticates the member cookie and verifies active membership of the host-resolved site. The host uses that site as the workspace and selects the Sable database `crm_<CMS tenant ID>/main` from the verified tenant. Contact, activity, follow-up, and opportunity reads and writes all check the site scope. The standalone Astro preview continues to use fictional data.

## Government contracts

- ContractorAI stages the SAM.gov contacts and source links in the same tenant Sable session as a new claim. The claim and CRM rows commit together in `ca_<tenant ID>/main`. The claim gate serializes concurrent updates; repeats preserve the existing CRM person and link. Releasing a claim preserves relationship history. A later claim can add contacts while preserving existing notes and audit history.
- Users explicitly link a selected vendor to a contract. Keep the vendor's source and the work they were considered for separate from the outcome of an actual engagement. The vendor timeline can show prior solicitations, role, quotes or outcomes and follow-ups.
- Share contacts and CRM work history across the authorized workspace. Keep authorship, timestamps, original source and linked contract. Users can add notes and log calls or meetings. A linked email must come from recorded application activity or an authorized mailbox import and remain deduplicated by provider and message identifier. Access to a CRM workspace does not confer access to a personal mailbox.

## Assistant and MCP

Start with an answer-only BeepBop drawer showing the current contact and contract context and citations to records the user can access. The host resolves authorization before context retrieval. Sending messages and changing CRM records require explicit application actions.

Expose MCP through the same authorized application services, beginning with contact search, relationship timelines and contract links. Require an MCP-audience access token, then resolve the workspace from the authenticated member and recheck permission for the operation. Audit MCP invocations and keep writable tools out of the initial surface until their permission checks and confirmation behavior are tested. [MCP authorization](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization)

## Design references

- [AeroCRM workspace design](DESIGN.md) records the Stitch concepts for Today, People, and Pipeline and the shared layout and interaction patterns.
- [ContractorAI government relationships](https://stitch.withgoogle.com/projects/6030877216682130823) adds contracting officer and vendor context to the existing ContractorAI layout. Open **ContractorAI — CRM relationships (Production Palette)**. The previously approved pharmacy detail screen remains a separate screen in the same project.
