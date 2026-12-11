namespace Aero.Crm.Host

open System
open System.Globalization
open System.Linq
open System.Threading.Tasks
open Aero.Cms.Abstractions.Authentication
open Aero.Cms.Core.Entities
open Aero.Cms.Hosting
open Aero.Core.Http
open Aero.Crm
open Aero.Crm.Sable
open AeroDB.Sable
open Microsoft.AspNetCore.Antiforgery
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Diagnostics
open Microsoft.AspNetCore.Http
open Microsoft.AspNetCore.Http.Metadata
open Microsoft.Extensions.DependencyInjection

[<CLIMutable>]
type ContactRequest = { Name: string; Company: string; Role: string; Email: string; OwnerId: string }

[<CLIMutable>]
type ActivityRequest = { PersonId: string; Kind: string; Text: string }

[<CLIMutable>]
type FollowUpRequest = { PersonId: string; Title: string; Due: DateOnly; OwnerId: string }

[<CLIMutable>]
type OpportunityRequest = {
    PersonId: string; Title: string; Due: DateOnly; OwnerId: string; Amount: decimal; Stage: string; Next: string
}

[<CLIMutable>]
type StageRequest = { Stage: string }

type private CrmApiStatusCodes() =
    interface ISkipStatusCodePagesMetadata

module CrmRoutes =
    let private asId (id: int64) = id.ToString(CultureInfo.InvariantCulture)

    let private parseId (value: string) =
        match Int64.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture) with
        | true, id when id > 0L -> Some id
        | _ -> None

    let private errorResponse = function
        | RelationshipError.Invalid field -> Results.BadRequest({| message = "Check the " + field + " field." |})
        | RelationshipError.ContactNotFound | RelationshipError.RecordNotFound -> Results.NotFound()
        | RelationshipError.Conflict -> Results.Conflict({| message = "This record changed. Refresh and try again." |})

    let private created result =
        match result with
        | Ok id -> Results.Json({| id = asId id |}, statusCode = 201)
        | Error error -> errorResponse error

    let private changed result =
        match result with
        | Ok () -> Results.NoContent()
        | Error error -> errorResponse error

    let private nameOf (memberRow: ExternalMember) =
        if String.IsNullOrWhiteSpace memberRow.DisplayName then "Workspace member" else memberRow.DisplayName

    let private withWorkspace
        (mutation: bool)
        (http: HttpContext)
        (action: IDocumentStore -> WorkspaceActor -> ISiteContext -> TimeProvider -> Task<IResult>) = task {
        http.Response.Headers.CacheControl <- "no-store"
        let statusPages = http.Features.Get<IStatusCodePagesFeature>()
        if not (isNull statusPages) then statusPages.Enabled <- false
        let services = http.RequestServices
        let principal = services.GetRequiredService<ICurrentPrincipal>()
        let site = services.GetRequiredService<ISiteContext>()

        if not principal.IsAuthenticated || principal.Kind <> Nullable PrincipalKind.ExternalMember
           || not principal.PrincipalId.HasValue || site.TenantId <= 0L then
            return Results.Unauthorized()
        else
            match WorkspaceActor.create site.SiteId principal.PrincipalId.Value with
            | Error _ -> return Results.Forbid()
            | Ok actor ->
                try
                    if mutation then
                        do! services.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http)
                    let! store = services.GetRequiredService<CrmTenantStores>().GetAsync(site.TenantId, http.RequestAborted)
                    return! action store actor site (services.GetRequiredService<TimeProvider>())
                with :? AntiforgeryValidationException ->
                    return Results.BadRequest({| message = "Refresh the page before changing workspace data." |})
    }

    let private roster (session: IQuerySession) (site: ISiteContext) ct = task {
        let tenantId, siteId = site.TenantId, site.SiteId
        let! assignments = session.Query<ExternalMemberSiteAssignment>()
                                .Where(fun row -> row.TenantId = tenantId && row.SiteId = siteId && row.IsActive)
                                .OrderBy(fun row -> row.ExternalMemberId).Take(1000).ToListAsync(ct)
        let ids = assignments |> Seq.map _.ExternalMemberId |> Seq.distinct |> Seq.toArray
        if ids.Length = 0 then return [||]
        else
            let! members = session.LoadManyAsync<ExternalMember>(ids, ct)
            return members |> Seq.filter (fun row -> not (isNull row) && row.IsActive) |> Seq.toArray
    }

    let private withOwner (http: HttpContext) (site: ISiteContext) ownerId action = task {
        match parseId ownerId with
        | None -> return errorResponse (RelationshipError.Invalid "owner")
        | Some id ->
            let session = http.RequestServices.GetRequiredService<IQuerySession>()
            let tenantId, siteId = site.TenantId, site.SiteId
            let! assignment = session.Query<ExternalMemberSiteAssignment>()
                                  .FirstOrDefaultAsync((fun row -> row.TenantId = tenantId && row.SiteId = siteId
                                                                   && row.ExternalMemberId = id && row.IsActive), http.RequestAborted)
            let! memberRow = session.LoadAsync<ExternalMember>(id, http.RequestAborted)
            if isNull assignment || isNull memberRow || not memberRow.IsActive then
                return errorResponse (RelationshipError.Invalid "owner")
            else return! action id
    }

    let private readWorkspace (http: HttpContext) =
        withWorkspace false http (fun store actor site clock -> task {
            let ct = http.RequestAborted
            let cms = http.RequestServices.GetRequiredService<IQuerySession>()
            let! members = roster cms site ct
            let! siteRow = cms.LoadAsync<SitesModel>(site.SiteId, ct)
            let! contacts, followUps, activities, opportunities = WorkspaceBoard(store, actor, clock).ReadAsync(ct)
            let token = http.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(http)
            let currentId = WorkspaceActor.memberId actor
            let ownerName id =
                members |> Array.tryFind (fun memberRow -> memberRow.Id = id)
                |> Option.map nameOf |> Option.defaultValue "Former member"

            return Results.Ok(
                {| name = if isNull siteRow || String.IsNullOrWhiteSpace siteRow.Name then "AeroCRM" else siteRow.Name
                   currentOwner = asId currentId
                   csrfToken = token.RequestToken
                   csrfHeader = token.HeaderName
                   owners = members |> Array.map (fun row -> {| id = asId row.Id; name = nameOf row |})
                   people = contacts |> Array.map (fun row ->
                       {| id = asId row.Id; name = row.Details.Name; role = row.JobTitle
                          company = row.Company; email = row.Details.Email |> Option.defaultValue ""; owner = asId row.OwnerId |})
                   followUps = followUps |> Array.map (fun row ->
                       {| id = asId row.Id; personId = asId row.ContactId; title = row.Title; due = row.DueDate
                          owner = asId row.OwnerMemberId; ``done`` = row.IsComplete |})
                   activities = activities |> Array.map (fun row ->
                       {| id = asId row.Id; personId = asId row.ContactId; kind = string row.Details.Kind; text = row.Details.Body
                          date = row.Details.OccurredOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); author = ownerName row.CreatedBy |})
                   deals = opportunities |> Array.map (fun row ->
                       {| id = asId row.Id; personId = asId row.ContactId; title = row.Title; due = row.DueDate
                          owner = asId row.OwnerMemberId; stage = row.Stage; amount = row.Amount; next = row.NextStep |}) |})
        })

    let private createContact (http: HttpContext) (input: ContactRequest) =
        withWorkspace true http (fun store actor site clock ->
            withOwner http site input.OwnerId (fun ownerId -> task {
                let details = { Name = input.Name; Kind = Person; Email = Option.ofObj input.Email; Phone = None }
                let! result = WorkspaceRelationships(store, actor, clock)
                                  .CreateWorkspaceContactAsync(details, input.Company, input.Role, ownerId, http.RequestAborted)
                return result |> Result.map _.Id |> created
            }))

    let private logActivity (http: HttpContext) (input: ActivityRequest) =
        withWorkspace true http (fun store actor _ clock -> task {
            let kind = match input.Kind with | "Note" -> Some Note | "Call" -> Some Call | _ -> None
            match parseId input.PersonId, kind with
            | Some contactId, Some validKind ->
                let activity = { Kind = validKind; Body = input.Text; OccurredOn = clock.GetUtcNow() }
                let! result = WorkspaceRelationships(store, actor, clock).AddActivityAsync(contactId, activity, http.RequestAborted)
                return result |> Result.map _.Id |> created
            | _ -> return errorResponse (RelationshipError.Invalid "contact or activity type")
        })

    let private createFollowUp (http: HttpContext) (input: FollowUpRequest) =
        withWorkspace true http (fun store actor site clock -> task {
            match parseId input.PersonId with
            | None -> return errorResponse (RelationshipError.Invalid "contact")
            | Some contactId ->
                return! withOwner http site input.OwnerId (fun ownerId -> task {
                    let! result = WorkspaceBoard(store, actor, clock)
                                      .CreateFollowUpAsync(contactId, input.Title, input.Due, ownerId, http.RequestAborted)
                    return created result
                })
        })

    let private createOpportunity (http: HttpContext) (input: OpportunityRequest) =
        withWorkspace true http (fun store actor site clock -> task {
            match parseId input.PersonId, OpportunityStage.parse input.Stage with
            | Some contactId, Ok stage ->
                return! withOwner http site input.OwnerId (fun ownerId -> task {
                    let! result = WorkspaceBoard(store, actor, clock).CreateOpportunityAsync(
                                      contactId, input.Title, input.Due, ownerId, input.Amount, stage, input.Next, http.RequestAborted)
                    return created result
                })
            | _, Error error -> return errorResponse error
            | _ -> return errorResponse (RelationshipError.Invalid "contact")
        })

    let private completeFollowUp (http: HttpContext) =
        withWorkspace true http (fun store actor _ clock -> task {
            match parseId (string http.Request.RouteValues["id"]) with
            | None -> return Results.NotFound()
            | Some recordId ->
                let! result = WorkspaceBoard(store, actor, clock).CompleteFollowUpAsync(recordId, http.RequestAborted)
                return changed result
        })

    let private moveOpportunity (http: HttpContext) (input: StageRequest) =
        withWorkspace true http (fun store actor _ clock -> task {
            match parseId (string http.Request.RouteValues["id"]), OpportunityStage.parse input.Stage with
            | Some recordId, Ok stage ->
                let! result = WorkspaceBoard(store, actor, clock).MoveOpportunityAsync(recordId, stage, http.RequestAborted)
                return changed result
            | _, Error error -> return errorResponse error
            | _ -> return Results.NotFound()
        })

    let map (app: WebApplication) =
        let group =
            app.MapGroup("/crm/api")
                .RequireAuthorization(ExternalMemberAuthenticationDefaults.Policy, ExternalMemberAuthenticationDefaults.SitePolicy)
                .WithMetadata(AeroCmsEndpointMetadata.Instance)
                .WithMetadata(CrmApiStatusCodes())
        group.MapGet("/workspace", Func<HttpContext, Task<IResult>>(readWorkspace)) |> ignore
        group.MapPost("/contacts", Func<HttpContext, ContactRequest, Task<IResult>>(createContact)) |> ignore
        group.MapPost("/activities", Func<HttpContext, ActivityRequest, Task<IResult>>(logActivity)) |> ignore
        group.MapPost("/follow-ups", Func<HttpContext, FollowUpRequest, Task<IResult>>(createFollowUp)) |> ignore
        group.MapPost("/opportunities", Func<HttpContext, OpportunityRequest, Task<IResult>>(createOpportunity)) |> ignore
        group.MapPost("/follow-ups/{id}/complete", Func<HttpContext, Task<IResult>>(completeFollowUp)) |> ignore
        group.MapPost("/opportunities/{id}/stage", Func<HttpContext, StageRequest, Task<IResult>>(moveOpportunity)) |> ignore
