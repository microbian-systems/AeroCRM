namespace Aero.Crm.Sable

open System
open System.Globalization
open System.Linq
open System.Threading
open Aero.Crm
open Aero.Crm.Sable.Data
open AeroDB.Sable

type WorkspaceBoard(store: IDocumentStore, actor: WorkspaceActor, clock: TimeProvider) =
    let workspaceId = WorkspaceActor.workspaceId actor
    let memberId = WorkspaceActor.memberId actor

    let saveVersioned (session: IDocumentSession) ct = task {
        try
            let! _ = session.SaveChangesAsync(ct)
            return Ok ()
        with :? ConcurrencyException ->
            return Error RelationshipError.Conflict
    }

    let dateText (date: DateOnly) = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)

    let validateWork title due =
        Relationships.validateWorkTitle title
        |> Result.bind (fun validTitle ->
            Relationships.validateDueDate due
            |> Result.map (fun date -> validTitle, dateText date))

    let contactInWorkspace (session: IDocumentSession) (contactId: int64) (ct: CancellationToken) = task {
        let! contact = session.LoadAsync<ContactRecord>(contactId, ct)
        return not (isNull contact) && contact.WorkspaceId = workspaceId
    }

    member _.ReadAsync(ct: CancellationToken) = task {
        use! session = store.QuerySessionAsync(ct)
        let! people = session.Query<ContactRecord>().Where(fun row -> row.WorkspaceId = workspaceId)
                          .OrderBy(fun row -> row.Name).ThenBy(fun row -> row.Id).Take(1000).ToListAsync(ct)
        let! followUps = session.Query<FollowUpRecord>().Where(fun row -> row.WorkspaceId = workspaceId && not row.IsComplete)
                             .OrderBy(fun row -> row.DueDate).ThenBy(fun row -> row.Id).Take(1000).ToListAsync(ct)
        let! activities = session.Query<ActivityRecord>().Where(fun row -> row.WorkspaceId = workspaceId)
                              .OrderByDescending(fun row -> row.OccurredOn).ThenByDescending(fun row -> row.Id).Take(1000).ToListAsync(ct)
        let! opportunities = session.Query<OpportunityRecord>().Where(fun row -> row.WorkspaceId = workspaceId)
                                 .OrderByDescending(fun row -> row.CreatedOn).ThenByDescending(fun row -> row.Id).Take(1000).ToListAsync(ct)
        return people |> Seq.map Records.contact |> Seq.toArray,
               followUps |> Seq.toArray,
               activities |> Seq.map Records.activity |> Seq.toArray,
               opportunities |> Seq.toArray
    }

    member _.CreateFollowUpAsync(contactId: int64, title, due, ownerId, ct: CancellationToken) = task {
        match validateWork title due with
        | Error error -> return Error error
        | Ok (validTitle, dueDate) ->
            use! session = store.LightweightSessionAsync(ct)
            let! validContact = contactInWorkspace session contactId ct
            if not validContact then return Error RelationshipError.ContactNotFound
            else
                let row = FollowUpRecord(WorkspaceId = workspaceId, ContactId = contactId, Title = validTitle,
                                         DueDate = dueDate, OwnerMemberId = ownerId, CreatedByMemberId = memberId,
                                         CreatedOn = clock.GetUtcNow())
                session.Insert<FollowUpRecord>([| row |])
                let! _ = session.SaveChangesAsync(ct)
                return Ok row.Id
    }

    member _.CreateOpportunityAsync(contactId: int64, title, due, ownerId, amount: decimal, stage: OpportunityStage, next, ct: CancellationToken) = task {
        let validated =
            validateWork title due
            |> Result.bind (fun (validTitle, dueDate) ->
                Relationships.validateNextStep next
                |> Result.map (fun nextStep -> validTitle, dueDate, nextStep))
        match validated with
        | Error error -> return Error error
        | Ok _ when amount < 0m || amount > 1000000000m || Decimal.Round(amount, 2) <> amount ->
            return Error(RelationshipError.Invalid "amount")
        | Ok (validTitle, dueDate, nextStep) ->
            use! session = store.LightweightSessionAsync(ct)
            let! validContact = contactInWorkspace session contactId ct
            if not validContact then return Error RelationshipError.ContactNotFound
            else
                let row = OpportunityRecord(WorkspaceId = workspaceId, ContactId = contactId, Title = validTitle,
                                            DueDate = dueDate, OwnerMemberId = ownerId, Amount = amount, Stage = string stage,
                                            NextStep = nextStep, CreatedByMemberId = memberId, CreatedOn = clock.GetUtcNow())
                session.Insert<OpportunityRecord>([| row |])
                let! _ = session.SaveChangesAsync(ct)
                return Ok row.Id
    }

    member _.CompleteFollowUpAsync(id: int64, ct: CancellationToken) = task {
        use! session = store.LightweightSessionAsync(ct)
        let! row = session.LoadAsync<FollowUpRecord>(id, ct)
        if isNull row || row.WorkspaceId <> workspaceId then return Error RelationshipError.RecordNotFound
        elif row.IsComplete then return Ok ()
        else
            row.IsComplete <- true
            row.ModifiedOn <- Nullable(clock.GetUtcNow())
            row.ModifiedByMemberId <- Nullable memberId
            session.UpdateExpectedVersion(row, row.Version)
            return! saveVersioned session ct
    }

    member _.MoveOpportunityAsync(id: int64, stage: OpportunityStage, ct: CancellationToken) = task {
        use! session = store.LightweightSessionAsync(ct)
        let! row = session.LoadAsync<OpportunityRecord>(id, ct)
        if isNull row || row.WorkspaceId <> workspaceId then return Error RelationshipError.RecordNotFound
        elif row.Stage = string stage then return Ok ()
        else
            row.Stage <- string stage
            row.ModifiedOn <- Nullable(clock.GetUtcNow())
            row.ModifiedByMemberId <- Nullable memberId
            session.UpdateExpectedVersion(row, row.Version)
            return! saveVersioned session ct
    }
