namespace Aero.Crm

open System
open System.Net.Mail

type ContactKind =
    | Person
    | Organization

type ContactInput = {
    Name: string
    Kind: ContactKind
    Email: string option
    Phone: string option
}

type Contact = {
    Id: int64
    Details: ContactInput
    Company: string
    JobTitle: string
    OwnerId: int64
    CreatedOn: DateTimeOffset
    CreatedBy: int64
}

type ActivityKind =
    | Note
    | Call
    | Email
    | Meeting

type ActivityInput = {
    Kind: ActivityKind
    Body: string
    OccurredOn: DateTimeOffset
}

type Activity = {
    Id: int64
    ContactId: int64
    Details: ActivityInput
    CreatedOn: DateTimeOffset
    CreatedBy: int64
}

[<RequireQualifiedAccess>]
type RelationshipError =
    | Invalid of field: string
    | ContactNotFound
    | RecordNotFound
    | Conflict

/// Resolve both identifiers through the host's authenticated workspace context.
/// A route or MCP client must never construct this scope from request fields.
type WorkspaceActor = private { WorkspaceId: int64; MemberId: int64 }

module WorkspaceActor =
    let create workspaceId memberId =
        if workspaceId <= 0L then Error(RelationshipError.Invalid "workspace")
        elif memberId <= 0L then Error(RelationshipError.Invalid "member")
        else Ok { WorkspaceId = workspaceId; MemberId = memberId }

    let workspaceId scope = scope.WorkspaceId
    let memberId scope = scope.MemberId

module Relationships =
    let private text field limit (value: string) =
        let trimmed = if isNull value then "" else value.Trim()
        if trimmed.Length = 0 || trimmed.Length > limit then Error(RelationshipError.Invalid field)
        else Ok trimmed

    let private optional field limit = function
        | Some value when not (String.IsNullOrWhiteSpace value) -> text field limit value |> Result.map Some
        | _ -> Ok None

    let private email = function
        | None -> Ok None
        | Some (value: string) ->
            match MailAddress.TryCreate(value) with
            | true, address when address.Address = value -> Ok(Some address.Address)
            | _ -> Error(RelationshipError.Invalid "email")

    let validateContact (input: ContactInput) =
        text "name" 200 input.Name
        |> Result.bind (fun name ->
            optional "email" 254 input.Email
            |> Result.bind email
            |> Result.bind (fun emailAddress ->
                optional "phone" 80 input.Phone
                |> Result.map (fun phone -> { input with Name = name; Email = emailAddress; Phone = phone })))

    let validateActivity (now: DateTimeOffset) (input: ActivityInput) =
        if input.OccurredOn = DateTimeOffset.MinValue || input.OccurredOn > now then
            Error(RelationshipError.Invalid "occurredOn")
        else
            text "body" 4000 input.Body
            |> Result.map (fun body -> { input with Body = body; OccurredOn = input.OccurredOn.ToUniversalTime() })

    let validateContactProfile company jobTitle =
        text "company" 120 company
        |> Result.bind (fun organization ->
            optional "jobTitle" 120 (Option.ofObj jobTitle)
            |> Result.map (fun role -> organization, Option.defaultValue "" role))

    let validateWorkTitle title = text "title" 160 title
    let validateNextStep nextStep = text "nextStep" 160 nextStep

    let validateDueDate (date: DateOnly) =
        if date < DateOnly(2000, 1, 1) || date > DateOnly(2099, 12, 31) then
            Error(RelationshipError.Invalid "due")
        else Ok date

[<RequireQualifiedAccess>]
type OpportunityStage =
    | Qualified
    | Discovery
    | Proposal
    | Negotiation
    | Won
    | Lost

module OpportunityStage =
    let parse = function
        | "Qualified" -> Ok OpportunityStage.Qualified
        | "Discovery" -> Ok OpportunityStage.Discovery
        | "Proposal" -> Ok OpportunityStage.Proposal
        | "Negotiation" -> Ok OpportunityStage.Negotiation
        | "Won" -> Ok OpportunityStage.Won
        | "Lost" -> Ok OpportunityStage.Lost
        | _ -> Error(RelationshipError.Invalid "stage")
