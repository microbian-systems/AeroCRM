namespace Aero.Crm.Sable

open System
open System.Linq
open System.Threading
open Aero.Crm
open Aero.Crm.Sable.Data
open AeroDB.Sable

module internal Records =
    let contactKind = function Person -> "person" | Organization -> "organization"
    let activityKind = function Note -> "note" | Call -> "call" | Email -> "email" | Meeting -> "meeting"

    let contact (row: ContactRecord) : Contact =
        let kind =
            match row.Kind with
            | "person" -> Person
            | "organization" -> Organization
            | _ -> invalidOp "Unknown CRM contact kind."
        { Id = row.Id
          Details = { Name = row.Name; Kind = kind; Email = Option.ofObj row.Email; Phone = Option.ofObj row.Phone }
          Company = if isNull row.Company then "" else row.Company
          JobTitle = if isNull row.JobTitle then "" else row.JobTitle
          OwnerId = row.OwnerMemberId.GetValueOrDefault(row.CreatedByMemberId)
          CreatedOn = row.CreatedOn; CreatedBy = row.CreatedByMemberId }

    let activity (row: ActivityRecord) : Activity =
        let kind =
            match row.Kind with
            | "note" -> Note
            | "call" -> Call
            | "email" -> Email
            | "meeting" -> Meeting
            | _ -> invalidOp "Unknown CRM activity kind."
        { Id = row.Id; ContactId = row.ContactId
          Details = { Kind = kind; Body = row.Body; OccurredOn = row.OccurredOn }
          CreatedOn = row.CreatedOn; CreatedBy = row.CreatedByMemberId }

/// The host owns the tenant store and resolves the active workspace actor.
/// Every read respects the actor's scope, including direct lookup by ID.
type WorkspaceRelationships(store: IDocumentStore, actor: WorkspaceActor, clock: TimeProvider) =
    let workspaceId = WorkspaceActor.workspaceId actor
    let memberId = WorkspaceActor.memberId actor

    let createContact input company jobTitle ownerId (ct: CancellationToken) = task {
        match Relationships.validateContact input with
        | Error error -> return Error error
        | Ok contact ->
            let row = ContactRecord(WorkspaceId = workspaceId, Name = contact.Name, Kind = Records.contactKind contact.Kind,
                                    Email = Option.toObj contact.Email, Phone = Option.toObj contact.Phone,
                                    Company = company, JobTitle = jobTitle, OwnerMemberId = Nullable ownerId,
                                    CreatedOn = clock.GetUtcNow(), CreatedByMemberId = memberId)
            use! session = store.LightweightSessionAsync(ct)
            session.Insert<ContactRecord>([| row |])
            let! _ = session.SaveChangesAsync(ct)
            return Ok (Records.contact row)
    }

    member _.CreateContactAsync(input, ct: CancellationToken) =
        createContact input null null memberId ct

    member _.CreateWorkspaceContactAsync(input, company, jobTitle, ownerId, ct: CancellationToken) =
        match Relationships.validateContactProfile company jobTitle with
        | Error error -> System.Threading.Tasks.Task.FromResult(Error error)
        | Ok (organization, role) -> createContact input organization role ownerId ct

    member _.RecentContactsAsync(ct: CancellationToken) = task {
        use! session = store.QuerySessionAsync(ct)
        let! rows = session.Query<ContactRecord>().Where(fun row -> row.WorkspaceId = workspaceId)
                       .OrderByDescending(fun row -> row.CreatedOn).ThenByDescending(fun row -> row.Id).Take(100).ToListAsync(ct)
        return rows |> Seq.map Records.contact |> Seq.toArray
    }

    member _.AddActivityAsync(contactId: int64, input, ct: CancellationToken) = task {
        let now = clock.GetUtcNow()
        match Relationships.validateActivity now input with
        | Error error -> return Error error
        | Ok activity ->
            use! session = store.LightweightSessionAsync(ct)
            let! contact = session.LoadAsync<ContactRecord>(contactId, ct)
            if isNull contact || contact.WorkspaceId <> workspaceId then
                return Error RelationshipError.ContactNotFound
            else
                let row = ActivityRecord(WorkspaceId = workspaceId, ContactId = contactId, Kind = Records.activityKind activity.Kind,
                                         Body = activity.Body, OccurredOn = activity.OccurredOn,
                                         CreatedOn = now, CreatedByMemberId = memberId)
                session.Insert<ActivityRecord>([| row |])
                let! _ = session.SaveChangesAsync(ct)
                return Ok (Records.activity row)
    }

    member _.TimelineAsync(contactId: int64, ct: CancellationToken) = task {
        use! session = store.QuerySessionAsync(ct)
        let! contact = session.LoadAsync<ContactRecord>(contactId, ct)
        if isNull contact || contact.WorkspaceId <> workspaceId then
            return Error RelationshipError.ContactNotFound
        else
            let! rows = session.Query<ActivityRecord>().Where(fun row -> row.WorkspaceId = workspaceId && row.ContactId = contactId)
                           .OrderByDescending(fun row -> row.OccurredOn).ThenByDescending(fun row -> row.Id).Take(100).ToListAsync(ct)
            return Ok (rows |> Seq.map Records.activity |> Seq.toArray)
    }
