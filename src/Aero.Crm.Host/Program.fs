namespace Aero.Crm.Host

open System
open System.IO
open Aero.Cms.Hosting.Defaults
open Aero.Cms.Modules.Commerce.Client
open Aero.Cms.Modules.Identity
open Aero.Cms.Web.Bootstrap
open Aero.Core.Extensions
open Microsoft.AspNetCore.Authorization
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Identity
open Microsoft.Extensions.Configuration
open Microsoft.Extensions.Configuration.EnvironmentVariables
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Logging
open Serilog

type private HostMarker = class end

module Program =
    let private loadSetupSettings (builder: WebApplicationBuilder) =
        let configuredDirectory = builder.Configuration["AeroCms:Configuration:SettingsDirectory"]

        if String.IsNullOrWhiteSpace(configuredDirectory) then
            invalidOp "Configure AeroCms:Configuration:SettingsDirectory for this AeroCRM instance."

        let settingsDirectory = Path.GetFullPath(configuredDirectory, builder.Environment.ContentRootPath)
        Directory.CreateDirectory(settingsDirectory) |> ignore

        // As in the standalone CMS, saved setup settings yield to environment and command-line overrides.
        if Path.GetRelativePath(builder.Environment.ContentRootPath, settingsDirectory) <> "." then
            let path = Path.Combine(settingsDirectory, $"appsettings.{builder.Environment.EnvironmentName}.json")
            let sources = builder.Configuration.Sources
            builder.Configuration.AddJsonFile(path, optional = true, reloadOnChange = false) |> ignore
            let savedSettings = sources[sources.Count - 1]
            sources.RemoveAt(sources.Count - 1)

            let environmentSourceIndex =
                sources
                |> Seq.indexed
                |> Seq.filter (fun (_, source) ->
                    match source with
                    | :? EnvironmentVariablesConfigurationSource as environment -> String.IsNullOrEmpty(environment.Prefix)
                    | _ -> false)
                |> Seq.tryLast
                |> Option.map fst
                |> Option.defaultValue sources.Count

            sources.Insert(environmentSourceIndex, savedSettings)

        settingsDirectory

    let build (args: string array) =
        task {
            let builder = WebApplication.CreateBuilder(args)
            let setupSettingsDirectory = loadSetupSettings builder
            let! logger = builder.Services.ConfigureLogging(builder.Configuration, "AeroCRM")
            Log.Logger <- logger

            builder.Services.AddAuthentication(fun authentication ->
                authentication.DefaultScheme <- ManagerRecoveryDefaults.ManagerScheme
                authentication.DefaultAuthenticateScheme <- ManagerRecoveryDefaults.ManagerScheme
                authentication.DefaultChallengeScheme <- ManagerRecoveryDefaults.ManagerScheme
                authentication.DefaultSignInScheme <- IdentityConstants.ApplicationScheme)
            |> ignore

            builder.Services.AddAuthorization(fun authorization ->
                authorization.DefaultPolicy <-
                    AuthorizationPolicyBuilder(ManagerRecoveryDefaults.ManagerScheme).RequireAuthenticatedUser().Build())
            |> ignore

            let! _ =
                builder
                    .AddAeroCms(AeroCmsDefaultCatalog.Catalog)
                    .WithSetupSettingsDirectory(setupSettingsDirectory)
                    .RegisterHostAsync(typeof<HostMarker>.Assembly)

            builder.Services.AddAeroCommerceClient() |> ignore

            let website = builder.Configuration["AeroCrm:WebsiteDirectory"]
            if not (String.IsNullOrWhiteSpace website) then
                builder.Services.AddSingleton<CrmTenantStores>() |> ignore
                CrmWebsite.addCookieResponses builder.Services

            let app = builder.Build()
            if not (String.IsNullOrWhiteSpace website) then
                CrmWebsite.useAssets app website
            app.UseAeroCms() |> ignore
            if not (String.IsNullOrWhiteSpace website) then
                app.Services.GetRequiredService<CrmTenantStores>() |> ignore
                CrmWebsite.map app website
                CrmRoutes.map app
            app.MapAeroCms() |> ignore
            app.UseAeroCmsTerminalPipeline() |> ignore
            app.Logger.LogInformation("AeroCRM composed the AeroCMS application host.")
            return app
        }

    [<EntryPoint>]
    let main args =
        let app = (build args).GetAwaiter().GetResult()
        app.Run()
        0
