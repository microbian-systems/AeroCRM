namespace Aero.Crm.Host

open System
open System.IO
open System.Net
open System.Threading.Tasks
open Aero.Cms.Abstractions.Authentication
open Microsoft.AspNetCore.Antiforgery
open Microsoft.AspNetCore.Authentication.Cookies
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.FileProviders

module CrmWebsite =
    let private signIn (http: HttpContext) =
        http.Response.Headers.CacheControl <- "no-store"
        let tokens = http.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(http)
        let field = WebUtility.HtmlEncode(tokens.FormFieldName)
        let token = WebUtility.HtmlEncode(tokens.RequestToken)
        let html = $"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Sign in · AeroCRM</title>
<style>
body {{ margin: 0; padding: 1.25rem; background: #faf9f6; color: #1a1c1a; font: 1rem/1.5 system-ui,sans-serif; }}
main {{ max-width: 26rem; margin: min(10vh,6rem) auto; padding: 1.5rem; background: white; border: 1px solid #c8c5d3; border-radius: .5rem; }}
form, label {{ display: grid; gap: .5rem; }} form {{ gap: 1rem; }}
input, button {{ font: inherit; padding: .55rem; border: 1px solid #777682; border-radius: .25rem; }}
button {{ color: white; background: #312e81; border-color: #312e81; font-weight: 600; }}
:focus-visible {{ outline: 2px solid #312e81; outline-offset: 3px; }}
</style>
</head>
<body><main>
<p>AeroCRM</p><h1>Sign in to your workspace</h1>
<form method="post" action="/api/v1/member/local/login">
<input type="hidden" name="{field}" value="{token}">
<input type="hidden" name="returnPath" value="/crm/">
<label>Email <input name="email" type="email" autocomplete="username" required maxlength="254"></label>
<label>Password <input name="password" type="password" autocomplete="current-password" required></label>
<button type="submit">Sign in</button>
</form>
</main></body></html>"""
        Results.Content(html, "text/html; charset=utf-8")

    let addCookieResponses (services: IServiceCollection) =
        services.PostConfigure<CookieAuthenticationOptions>(ExternalMemberAuthenticationDefaults.Scheme, fun options ->
            let login = options.Events.OnRedirectToLogin
            let denied = options.Events.OnRedirectToAccessDenied
            options.Events.OnRedirectToLogin <- fun context ->
                if context.Request.Path.StartsWithSegments(PathString "/crm/api") then
                    context.Response.StatusCode <- StatusCodes.Status401Unauthorized
                    context.Response.Headers.CacheControl <- "no-store"
                    context.Response.WriteAsJsonAsync({| message = "Sign in to AeroCRM." |})
                else login.Invoke(context)
            options.Events.OnRedirectToAccessDenied <- fun context ->
                if context.Request.Path.StartsWithSegments(PathString "/crm/api") then
                    context.Response.StatusCode <- StatusCodes.Status403Forbidden
                    context.Response.Headers.CacheControl <- "no-store"
                    context.Response.WriteAsJsonAsync({| message = "You do not have access to this workspace." |})
                else denied.Invoke(context))
        |> ignore

    let useAssets (app: WebApplication) (directory: string) =
        let root = Path.GetFullPath(directory, app.Environment.ContentRootPath)
        let assets = Path.Combine(root, "_astro")
        if not (Directory.Exists assets) then
            invalidOp "Build the connected Astro website before configuring AeroCrm:WebsiteDirectory."
        let provider = new PhysicalFileProvider(assets)
        app.Lifetime.ApplicationStopped.Register(fun () -> provider.Dispose()) |> ignore
        // StaticFileMiddleware must precede the CMS catch-all endpoint selection.
        app.UseStaticFiles(StaticFileOptions(FileProvider = provider, RequestPath = PathString "/crm/_astro")) |> ignore

    let map (app: WebApplication) (directory: string) =
        let root = Path.GetFullPath(directory, app.Environment.ContentRootPath)
        let pages = [ "/crm/", "index.html"; "/crm/people", "people/index.html"; "/crm/pipeline", "pipeline/index.html" ]
        if pages |> List.exists (fun (_, page) -> not (File.Exists(Path.Combine(root, page)))) then
            invalidOp "The configured Astro distribution is missing CRM pages."
        app.MapGet("/crm/sign-in", Func<HttpContext, IResult>(signIn)).AllowAnonymous() |> ignore
        for route, page in pages do
            let file = Path.Combine(root, page)
            app.MapGet(route, Func<HttpContext, IResult>(fun http ->
                http.Response.Headers.CacheControl <- "no-store"
                Results.File(file, "text/html; charset=utf-8"))).AllowAnonymous() |> ignore
