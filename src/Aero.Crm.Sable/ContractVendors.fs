namespace Aero.Crm.Sable

open System
open System.Linq
open System.Security.Cryptography
open System.Text
open System.Threading
open Aero.Crm
open Aero.Crm.Sable.Data
open AeroDB.Sable

type VendorContactInput =
    { Name: string; Email: string option; Phone: string option; Address: string option
      WebsiteUrl: string option; SourceUrl: string option }

type LinkedVendor =
    { LinkId: int64; Contact: Contact; Address: string option; WebsiteUrl: string option; SourceUrl: string option }

/// Mutations are staged in the host's authorized claim session.
module ContractVendors =
    let private website field = function
        | None -> Ok None
        | Some (value: string) ->
            match Uri.TryCreate(value.Trim(), UriKind.Absolute) with
            | true, uri when value.Length <= 2048 && uri.Scheme = Uri.UriSchemeHttps && uri.UserInfo = "" && uri.IsDefaultPort && uri.Host <> "" -> Ok (Some uri)
            | _ -> Error (RelationshipError.Invalid field)

    let private linkFor (session: IQuerySession) workspace key =
        session.Query<ContractContactLinkRecord>().Where(fun row -> row.WorkspaceId = workspace && row.SolicitationKey = key && row.SourceRole = "vendor")

    let private validLink (session: IQuerySession) workspace key (linkId: int64) (ct: CancellationToken) = task {
        let! link = session.LoadAsync<ContractContactLinkRecord>(linkId, ct)
        if isNull link || link.WorkspaceId <> workspace || link.SolicitationKey <> key || link.SourceRole <> "vendor" then
            return Error RelationshipError.RecordNotFound
        else
            let! contact = session.LoadAsync<ContactRecord>(link.ContactId, ct)
            if isNull contact || contact.WorkspaceId <> workspace || contact.Kind <> "organization" then
                return Error RelationshipError.ContactNotFound
            else return Ok (link, contact)
    }

    let stage (actor: WorkspaceActor) (source: ContractContactSource) (now: DateTimeOffset) (input: VendorContactInput)
              (session: IDocumentSession) (ct: CancellationToken) = task {
        let workspace, memberId = WorkspaceActor.workspaceId actor, WorkspaceActor.memberId actor
        let address = input.Address |> Option.map _.Trim() |> Option.filter (String.IsNullOrEmpty >> not)
        let details = Relationships.validateContact { Name = input.Name; Kind = Organization; Email = input.Email; Phone = input.Phone }
        match details, website "website" input.WebsiteUrl, website "source" input.SourceUrl with
        | Error error, _, _ | _, Error error, _ | _, _, Error error -> return Error error
        | _ when address |> Option.exists (fun value -> value.Length > 400) -> return Error (RelationshipError.Invalid "address")
        | Ok contact, Ok site, Ok provenance ->
            let domain = site |> Option.map (fun uri -> uri.IdnHost.ToUpperInvariant().Replace("WWW.", "", StringComparison.Ordinal)) |> Option.defaultValue ""
            let identityText = "vendor:" + contact.Name.ToUpperInvariant() + "|" + domain
            let identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identityText)))
            let known = session.Query<ContractContactLinkRecord>().Where(fun row -> row.WorkspaceId = workspace && row.SourceIdentity = identity && row.SourceRole = "vendor")
            let! existingLink = known.Where(fun row -> row.SolicitationKey = source.SolicitationKey).FirstOrDefaultAsync(ct)
            if not (isNull existingLink) then return Ok existingLink.Id
            else
                let! count = (linkFor session workspace source.SolicitationKey).CountAsync(ct)
                if count >= 100 then return Error (RelationshipError.Invalid "vendor limit")
                else
                    let! existingVendor = known.OrderBy(fun row -> row.Id).FirstOrDefaultAsync(ct)
                    let vendorId =
                        if not (isNull existingVendor) then existingVendor.ContactId
                        else
                            let row = ContactRecord(Id = SnowflakeGenerator.NewId(), WorkspaceId = workspace, Name = contact.Name,
                                Kind = "organization", Email = Option.toObj contact.Email, Phone = Option.toObj contact.Phone,
                                OwnerMemberId = Nullable memberId, CreatedOn = now, CreatedByMemberId = memberId)
                            session.Insert<ContactRecord>([|row|])
                            row.Id
                    let link = ContractContactLinkRecord(Id = SnowflakeGenerator.NewId(), WorkspaceId = workspace, ContactId = vendorId,
                        SourceIdentity = identity, SourceRole = "vendor", SolicitationKey = source.SolicitationKey,
                        SolicitationNumber = source.SolicitationNumber, NoticeId = source.NoticeId, ContractTitle = source.Title,
                        Address = Option.toObj address, WebsiteUrl = (site |> Option.map _.AbsoluteUri |> Option.toObj),
                        SourceUrl = (provenance |> Option.map _.AbsoluteUri |> Option.toObj), CreatedOn = now, CreatedByMemberId = memberId)
                    session.Insert<ContractContactLinkRecord>([|link|])
                    return Ok link.Id
    }

    let read actor key (session: IQuerySession) (ct: CancellationToken) = task {
        let workspace = WorkspaceActor.workspaceId actor
        let! links = (linkFor session workspace key).OrderByDescending(fun row -> row.Id).Take(100).ToListAsync(ct)
        if links.Count = 0 then return [||]
        else
            let! contacts = session.LoadManyAsync<ContactRecord>(links |> Seq.map _.ContactId |> Seq.distinct |> Seq.toArray, ct)
            let people = contacts |> Seq.filter (fun row -> not (isNull row) && row.WorkspaceId = workspace) |> Seq.map (fun row -> row.Id, row) |> Map.ofSeq
            return links |> Seq.choose (fun row -> people |> Map.tryFind row.ContactId |> Option.map (fun contact ->
                { LinkId = row.Id; Contact = Records.contact contact; Address = Option.ofObj row.Address
                  WebsiteUrl = Option.ofObj row.WebsiteUrl; SourceUrl = Option.ofObj row.SourceUrl })) |> Seq.toArray
    }

    let timeline actor key linkId (session: IQuerySession) (ct: CancellationToken) = task {
        let workspace = WorkspaceActor.workspaceId actor
        let! checkedLink = validLink session workspace key linkId ct
        match checkedLink with
        | Error error -> return Error error
        | Ok (_, contact) ->
            let linkedId, contactId = Nullable linkId, contact.Id
            let! rows = session.Query<ActivityRecord>().Where(fun row -> row.WorkspaceId = workspace && row.ContractLinkId = linkedId && row.ContactId = contactId)
                                .OrderByDescending(fun row -> row.Id).Take(50).ToListAsync(ct)
            return Ok (rows |> Seq.map Records.activity |> Seq.toArray)
    }

    let stageActivity actor key linkId (requestId: string) (now: DateTimeOffset) input (session: IDocumentSession) (ct: CancellationToken) = task {
        let workspace, memberId = WorkspaceActor.workspaceId actor, WorkspaceActor.memberId actor
        match Relationships.validateActivity now input with
        | Error error -> return Error error
        | Ok _ when input.Kind <> Note && input.Kind <> Call -> return Error (RelationshipError.Invalid "activity type")
        | Ok activity ->
            let! checkedLink = validLink session workspace key linkId ct
            match checkedLink with
            | Error error -> return Error error
            | Ok (_, contact) ->
                let linkedId = Nullable linkId
                let! previous = session.Query<ActivityRecord>()
                                        .Where(fun row -> row.WorkspaceId = workspace && row.ContractLinkId = linkedId && row.CreatedByMemberId = memberId && row.RequestId = requestId)
                                        .FirstOrDefaultAsync(ct)
                let kind = Records.activityKind activity.Kind
                if isNull previous then
                    let row = ActivityRecord(Id = SnowflakeGenerator.NewId(), WorkspaceId = workspace, ContactId = contact.Id,
                        ContractLinkId = linkedId, RequestId = requestId, Kind = kind, Body = activity.Body,
                        OccurredOn = activity.OccurredOn, CreatedOn = now, CreatedByMemberId = memberId)
                    session.Insert<ActivityRecord>([|row|])
                    return Ok ()
                elif previous.Kind = kind && previous.Body = activity.Body then return Ok ()
                else return Error RelationshipError.Conflict
    }
