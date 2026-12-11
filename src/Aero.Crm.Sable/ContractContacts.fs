namespace Aero.Crm.Sable

open System
open System.Linq
open System.Net.Mail
open System.Security.Cryptography
open System.Text
open System.Threading
open Aero.Crm
open Aero.Crm.Sable.Data
open AeroDB.Sable

type PublishedContact = { Name: string option; Email: string option; Phone: string option; Role: string }

type ContractContactSource =
    { SolicitationKey: string; SolicitationNumber: string; NoticeId: string; Title: string; Organization: string }

type LinkedContractContact =
    { LinkId: int64; Contact: Contact; Source: ContractContactSource; Role: string }

/// The caller serializes claim writes for the workspace and owns the commit.
module ContractContacts =
    let private bounded limit (value: string) =
        if String.IsNullOrWhiteSpace value then None else
        let trimmed = value.Trim()
        if trimmed.Length <= limit then Some trimmed else None

    let private candidate (source: ContractContactSource) (point: PublishedContact) =
        let email = point.Email |> Option.bind (bounded 254) |> Option.filter (fun value ->
            match MailAddress.TryCreate(value) with true, address -> address.Address = value | _ -> false)
        let phone = point.Phone |> Option.bind (bounded 80)
        let name = point.Name |> Option.bind (bounded 200)
        let role = bounded 120 point.Role |> Option.defaultValue "Point of contact"
        let normalize (value: string) = value.ToUpperInvariant()
        let identity =
            match email, phone, name with
            | Some address, _, _ -> Some ("email:" + normalize address)
            | None, Some number, _ -> Some ("phone:" + normalize number + "|" + (name |> Option.map normalize |> Option.defaultValue ""))
            | None, None, Some person -> Some ("name:" + source.SolicitationKey + "|" + normalize person)
            | _ -> None
        identity |> Option.map (fun key ->
            let digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))
            digest, (name |> Option.orElse email |> Option.defaultValue role), email, phone, role)

    let stage (actor: WorkspaceActor) (now: DateTimeOffset) source (points: PublishedContact list)
              (session: IDocumentSession) (ct: CancellationToken) = task {
        let workspace = WorkspaceActor.workspaceId actor
        let memberId = WorkspaceActor.memberId actor
        for identity, name, email, phone, role in points |> List.choose (candidate source) |> List.distinctBy (fun (key, _, _, _, _) -> key) do
            let related = session.Query<ContractContactLinkRecord>()
                                .Where(fun row -> row.WorkspaceId = workspace && row.SourceIdentity = identity)
            let! linked = related.Where(fun row -> row.SolicitationKey = source.SolicitationKey).AnyAsync(ct)
            if not linked then
                let! existing = related.OrderBy(fun row -> row.Id).FirstOrDefaultAsync(ct)
                let contactId =
                    if not (isNull existing) then existing.ContactId
                    else
                        let contact = ContactRecord(Id = SnowflakeGenerator.NewId(), WorkspaceId = workspace, Name = name,
                                                    Kind = "person", Email = Option.toObj email, Phone = Option.toObj phone,
                                                    Company = source.Organization, JobTitle = role, OwnerMemberId = Nullable memberId,
                                                    CreatedOn = now, CreatedByMemberId = memberId)
                        session.Insert<ContactRecord>([| contact |])
                        contact.Id
                session.Insert<ContractContactLinkRecord>([| ContractContactLinkRecord(
                    Id = SnowflakeGenerator.NewId(), WorkspaceId = workspace, ContactId = contactId, SourceIdentity = identity,
                    SolicitationKey = source.SolicitationKey, SolicitationNumber = source.SolicitationNumber,
                    NoticeId = source.NoticeId, ContractTitle = source.Title, Organization = source.Organization, SourceRole = role,
                    CreatedOn = now, CreatedByMemberId = memberId) |])
    }

    let read (actor: WorkspaceActor) (before: int64) (session: IQuerySession) (ct: CancellationToken) = task {
        let workspace = WorkspaceActor.workspaceId actor
        let! links = session.Query<ContractContactLinkRecord>()
                            .Where(fun row -> row.WorkspaceId = workspace && row.Id < before)
                            .OrderByDescending(fun row -> row.Id).Take(50).ToListAsync(ct)
        let ids = links |> Seq.map _.ContactId |> Seq.distinct |> Seq.toArray
        let! contacts = if ids.Length = 0 then System.Threading.Tasks.Task.FromResult<ContactRecord array>([||])
                        else task { let! found = session.LoadManyAsync<ContactRecord>(ids, ct) in return Seq.toArray found }
        let byId = contacts |> Seq.filter (fun row -> not (isNull row) && row.WorkspaceId = workspace) |> Seq.map (fun row -> row.Id, row) |> Map.ofSeq
        let rows = links |> Seq.choose (fun link ->
            byId |> Map.tryFind link.ContactId |> Option.map (fun contact ->
                { LinkId = link.Id; Contact = Records.contact contact; Role = link.SourceRole
                  Source = { SolicitationKey = link.SolicitationKey; SolicitationNumber = link.SolicitationNumber
                             NoticeId = link.NoticeId; Title = link.ContractTitle; Organization = link.Organization } })) |> Seq.toArray
        return rows, (if links.Count = 50 then Some links[49].Id else None)
    }
