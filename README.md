# AeroCRM

A browser CRM centered on people, follow-ups, and the history behind a relationship.

## Astro preview

```powershell
cd src/Aero.Crm.Website
npm ci
npm run dev -- --host 127.0.0.1
```

The standalone Astro preview includes Today, People, and Pipeline with fictional workspace data. Changes in this preview stay in the browser. Use the connected build below for AeroCMS sign-in and SurrealDB persistence.

## Run the AeroCMS-backed host locally

From the AeroCRM repository root, build the host against the same AeroCMS source checkout used by the relationship library. Start first-run setup on loopback with a separate local state directory for AeroCRM.

```powershell
$cmsSource = 'PATH_TO_AEROCMS'
dotnet build src/Aero.Crm.Host/Aero.Crm.Host.fsproj "-p:AeroCmsSourceRoot=$cmsSource"

$hostAssembly = (Resolve-Path src/Aero.Crm.Host/bin/Debug/net11.0/Aero.Crm.Host.dll).Path
$crmLocalState = Join-Path $env:LOCALAPPDATA 'AeroCRM'
New-Item -ItemType Directory -Force -Path $crmLocalState | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:34621'
$env:AeroCms__Configuration__SettingsDirectory = Join-Path $crmLocalState 'settings'
Push-Location $crmLocalState
try { dotnet $hostAssembly } finally { Pop-Location }
```

Open [the CMS setup wizard](http://127.0.0.1:34621/setup). Use a dedicated database configuration for AeroCRM. The shared Aero logger writes to the console and to `logs/aero-*.log` under the local state directory. AeroCMS supplies invitation-based member activation and sign-in after an administrator configures local member authentication.

## Connect the Astro workspace

1. Complete AeroCMS setup for the hostname members will use. Enable local member authentication and invite members through AeroCMS.
2. Set `AEROCRM_CONNECTED=1` and run `npm run build` from `src/Aero.Crm.Website`. Set the ASP.NET host's `AeroCrm__WebsiteDirectory` to the resulting `dist` path.
3. Supply `AeroCrm__Database__Endpoint` (a SurrealDB WebSocket URL ending in `/rpc`), `AeroCrm__Database__Username`, and `AeroCrm__Database__Password` through the host's protected configuration. The configured identity needs access to initialize and use the CRM's `crm_<CMS tenant ID>/main` namespaces. Keep these credentials in the host environment and use a dedicated connection for the CRM.
4. Restart the AeroCRM host and open `/crm/` on the configured CMS origin. The sign-in form uses AeroCMS's member login. After login, the CMS site selects the workspace. Contacts, notes, and pipeline state are shared with members of that site.

## Build the relationship library

Use .NET SDK 11 and an AeroCMS source checkout with its pinned AeroDB initialized. The current development build was verified against ContractorAI's AeroCMS revision `6fe04ed48e379118cc483a7d9579668e56bfda59`.

```powershell
dotnet build src/Aero.Crm.Sable/Aero.Crm.Sable.fsproj -p:AeroCmsSourceRoot=PATH_TO_AEROCMS
```

The relationship tests include a persistence check against a disposable SurrealDB 4 instance. Set `AEROCRM_TEST_SURREAL_ENDPOINT` to that instance's loopback WebSocket URL before running the test project. The fixture expects the database to be started with the test-only `root` credentials.

See [the architecture and ContractorAI integration](.docs/relationships-architecture.md).
