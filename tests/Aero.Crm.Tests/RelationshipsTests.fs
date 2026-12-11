namespace Aero.Crm.Tests

open System
open System.Threading
open Aero.Crm
open Aero.Crm.Sable
open Aero.Crm.Sable.Data
open AeroDB.Sable
open TUnit.Core

module private Fixture =
    let equal expected actual = if expected <> actual then failwithf "Expected %A, got %A." expected actual
    let ok = function Ok result -> result | Error error -> failwithf "Unexpected error: %A." error
    let contact = { Name = "Morgan Example"; Kind = Person; Email = Some "morgan@example.test"; Phone = None }

type RelationshipsTests() =
    [<Test>]
    member _.``Contact validation trims data and rejects addresses with a display name``() =
        let input = { Fixture.contact with Name = " Morgan Example "; Phone = Some " " }
        Fixture.equal Fixture.contact (Relationships.validateContact input |> Fixture.ok)
        let malformed = { input with Email = Some "Morgan <morgan@example.test>" }
        Fixture.equal (Error (RelationshipError.Invalid "email")) (Relationships.validateContact malformed)

    [<Test>]
    member _.``Notes normalize the occurrence timestamp and cannot be dated in the future``() =
        let now = DateTimeOffset(2026, 12, 11, 18, 0, 0, TimeSpan.Zero)
        let note = { Kind = Note; Body = "  Follow up about lead time. "; OccurredOn = now.ToOffset(TimeSpan.FromHours(-6.)) }
        let valid = Relationships.validateActivity now note |> Fixture.ok
        Fixture.equal "Follow up about lead time." valid.Body
        Fixture.equal TimeSpan.Zero valid.OccurredOn.Offset
        Fixture.equal (Error (RelationshipError.Invalid "occurredOn")) (Relationships.validateActivity now { note with OccurredOn = now.AddMinutes(1.) })

    [<Test>]
    member _.``A fresh Sable session shares the timeline within one workspace and denies another workspace``() = task {
        use timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30.))
        let ct = timeout.Token
        let endpoint = Environment.GetEnvironmentVariable("AEROCRM_TEST_SURREAL_ENDPOINT")
        match Uri.TryCreate(endpoint, UriKind.Absolute) with
        | true, uri when uri.Host = "127.0.0.1" && uri.Scheme = "ws" && uri.Port > 1024 && uri.AbsolutePath = "/rpc" -> ()
        | _ -> failwith "Set AEROCRM_TEST_SURREAL_ENDPOINT to the disposable loopback fixture."
        let scope = "aerocrm_relationship_tests_" + Guid.NewGuid().ToString("N")
        let options = StoreOptions(Endpoint = endpoint, Namespace = scope, Database = "main", Username = "root", Password = "root")
        RelationshipSchema.Configure options
        use store = new DocumentStore(options)
        do! store.InitializeAsync(ct)
        let relationships workspace memberId =
            WorkspaceRelationships(store, WorkspaceActor.create workspace memberId |> Fixture.ok, TimeProvider.System)
        let writer = relationships 11L 101L
        let teammate = relationships 11L 102L
        let outsider = relationships 12L 103L
        let! saved = writer.CreateContactAsync(Fixture.contact, ct)
        let contact = Fixture.ok saved
        let note = { Kind = Note; Body = "Sent the requested specification."; OccurredOn = DateTimeOffset.UtcNow }
        let! added = teammate.AddActivityAsync(contact.Id, note, ct)
        let activity = Fixture.ok added
        let! contacts = teammate.RecentContactsAsync(ct)
        let! timeline = (relationships 11L 104L).TimelineAsync(contact.Id, ct)
        let! otherContacts = outsider.RecentContactsAsync(ct)
        let! deniedRead = outsider.TimelineAsync(contact.Id, ct)
        let! deniedWrite = outsider.AddActivityAsync(contact.Id, note, ct)
        Fixture.equal [| contact |] contacts
        Fixture.equal [| activity |] (Fixture.ok timeline)
        Fixture.equal 102L activity.CreatedBy
        Fixture.equal [||] otherContacts
        Fixture.equal (Error RelationshipError.ContactNotFound) deniedRead
        Fixture.equal (Error RelationshipError.ContactNotFound) deniedWrite
    }

    [<Test>]
    member _.``Board persists completion and stage changes and rejects cross-workspace writes``() = task {
        use timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30.))
        let ct = timeout.Token
        let endpoint = Environment.GetEnvironmentVariable("AEROCRM_TEST_SURREAL_ENDPOINT")
        match Uri.TryCreate(endpoint, UriKind.Absolute) with
        | true, uri when uri.Host = "127.0.0.1" && uri.Scheme = "ws" && uri.Port > 1024 && uri.AbsolutePath = "/rpc" -> ()
        | _ -> failwith "Set AEROCRM_TEST_SURREAL_ENDPOINT to the disposable loopback fixture."
        let scope = "aerocrm_board_tests_" + Guid.NewGuid().ToString("N")
        let options = StoreOptions(Endpoint = endpoint, Namespace = scope, Database = "main", Username = "root", Password = "root")
        RelationshipSchema.Configure options
        use store = new DocumentStore(options)
        do! store.InitializeAsync(ct)
        let actor workspace id = WorkspaceActor.create workspace id |> Fixture.ok
        let clock = TimeProvider.System
        let writer, teammate, stranger = actor 11L 101L, actor 11L 102L, actor 12L 103L
        let contacts = WorkspaceRelationships(store, writer, clock)
        let! created = contacts.CreateWorkspaceContactAsync(Fixture.contact, "Example Studio", "Lead", 101L, ct)
        let contact = Fixture.ok created
        let board = WorkspaceBoard(store, writer, clock)
        let other = WorkspaceBoard(store, stranger, clock)
        let due = DateOnly(2026, 12, 15)
        let! followUp = board.CreateFollowUpAsync(contact.Id, "Send revised scope", due, 101L, ct)
        let followUpId = Fixture.ok followUp
        let! opportunity = board.CreateOpportunityAsync(contact.Id, "Upgrade", due, 102L, 1250.50m,
                                                        OpportunityStage.Discovery, "Review terms", ct)
        let dealId = Fixture.ok opportunity
        let! blockedLink = other.CreateFollowUpAsync(contact.Id, "Unwanted follow-up", due, 103L, ct)
        let! blockedCompletion = other.CompleteFollowUpAsync(followUpId, ct)
        let! blockedMove = other.MoveOpportunityAsync(dealId, OpportunityStage.Won, ct)
        Fixture.equal (Error RelationshipError.ContactNotFound) blockedLink
        Fixture.equal (Error RelationshipError.RecordNotFound) blockedCompletion
        Fixture.equal (Error RelationshipError.RecordNotFound) blockedMove
        let! otherPeople, otherFollowUps, _, otherOpportunities = other.ReadAsync(ct)
        Fixture.equal (0, 0, 0) (otherPeople.Length, otherFollowUps.Length, otherOpportunities.Length)

        let teammateBoard = WorkspaceBoard(store, teammate, clock)
        let! completed = teammateBoard.CompleteFollowUpAsync(followUpId, ct)
        let! moved = teammateBoard.MoveOpportunityAsync(dealId, OpportunityStage.Proposal, ct)
        Fixture.ok completed
        Fixture.ok moved

        let! people, openFollowUps, _, opportunities = board.ReadAsync(ct)
        Fixture.equal "Example Studio" people[0].Company
        Fixture.equal 0 openFollowUps.Length
        Fixture.equal "Proposal" opportunities[0].Stage
        Fixture.equal 1250.50m opportunities[0].Amount
        use! readback = store.QuerySessionAsync(ct)
        let! completedRow = readback.LoadAsync<FollowUpRecord>(followUpId, ct)
        Fixture.equal true completedRow.IsComplete
        Fixture.equal (Nullable 102L) completedRow.ModifiedByMemberId
        Fixture.equal (Nullable 102L) opportunities[0].ModifiedByMemberId
    }

    [<Test>]
    member _.``Claim contact staging rolls back, reuses people and isolates their source links``() = task {
        use timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30.))
        let ct = timeout.Token
        let endpoint = Environment.GetEnvironmentVariable("AEROCRM_TEST_SURREAL_ENDPOINT")
        match Uri.TryCreate(endpoint, UriKind.Absolute) with
        | true, uri when uri.Host = "127.0.0.1" && uri.Scheme = "ws" && uri.Port > 1024 && uri.AbsolutePath = "/rpc" -> ()
        | _ -> failwith "Set AEROCRM_TEST_SURREAL_ENDPOINT to the disposable loopback fixture."
        let scope = "aerocrm_claim_tests_" + Guid.NewGuid().ToString("N")
        let options = StoreOptions(Endpoint = endpoint, Namespace = scope, Database = "main", Username = "root", Password = "root")
        RelationshipSchema.Configure options
        use store = new DocumentStore(options)
        do! store.InitializeAsync(ct)
        let actor workspace id = WorkspaceActor.create workspace id |> Fixture.ok
        let writer, teammate, stranger = actor 11L 101L, actor 11L 102L, actor 12L 103L
        let source = { NoticeId = String('a', 32); SolicitationKey = "first"; SolicitationNumber = "EXAMPLE-1"
                       Title = "First solicitation"; Organization = "Example agency" }
        let point = { Name = Some "Morgan Example"; Email = Some "morgan@example.test"; Phone = Some "555-0100"; Role = "Primary" }
        let read scope = task {
            use! query = store.QuerySessionAsync(ct)
            let! rows, _ = ContractContacts.read scope Int64.MaxValue query ct
            return rows
        }
        let write commit contract = task {
            use! session = store.LightweightSessionAsync(ct)
            do! ContractContacts.stage writer DateTimeOffset.UtcNow contract [point; { point with Email = Some "MORGAN@example.test" }] session ct
            if commit then
                let! _ = session.SaveChangesAsync(ct)
                ()
        }
        do! write false source
        let! uncommitted = read teammate
        Fixture.equal 0 uncommitted.Length
        do! write true source
        do! write true source
        do! write true { source with NoticeId = String('b', 32); SolicitationKey = "second"; SolicitationNumber = "EXAMPLE-2" }
        let! contacts = read teammate
        Fixture.equal [|"EXAMPLE-2"; "EXAMPLE-1"|] (contacts |> Array.map (fun row -> row.Source.SolicitationNumber))
        Fixture.equal contacts[0].Contact.Id contacts[1].Contact.Id
        Fixture.equal (Some "555-0100") contacts[0].Contact.Details.Phone
        Fixture.equal 101L contacts[0].Contact.CreatedBy
        let! denied = read stranger
        Fixture.equal 0 denied.Length
    }

    [<Test>]
    member _.``Vendor links and logged activity persist without crossing contracts or workspaces``() = task {
        use timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30.))
        let ct = timeout.Token
        let endpoint = Environment.GetEnvironmentVariable("AEROCRM_TEST_SURREAL_ENDPOINT")
        match Uri.TryCreate(endpoint, UriKind.Absolute) with
        | true, uri when uri.Host = "127.0.0.1" && uri.Scheme = "ws" && uri.Port > 1024 && uri.AbsolutePath = "/rpc" -> ()
        | _ -> failwith "Set AEROCRM_TEST_SURREAL_ENDPOINT to the disposable loopback fixture."
        let scope = "aerocrm_vendor_tests_" + Guid.NewGuid().ToString("N")
        let options = StoreOptions(Endpoint = endpoint, Namespace = scope, Database = "main", Username = "root", Password = "root")
        RelationshipSchema.Configure options
        use store = new DocumentStore(options)
        do! store.InitializeAsync(ct)
        let writer = WorkspaceActor.create 11L 101L |> Fixture.ok
        let teammate = WorkspaceActor.create 11L 102L |> Fixture.ok
        let outsider = WorkspaceActor.create 12L 103L |> Fixture.ok
        let source = { NoticeId = String('a', 32); SolicitationKey = "contract-one"; SolicitationNumber = "EXAMPLE-1"; Title = "Example"; Organization = "" }
        let vendor = { Name = "Kestrel Systems"; Email = Some "office@kestrel.example.test"; Phone = Some "555-0100"
                       Address = Some "100 Main Street"; WebsiteUrl = Some "https://kestrel.example.test/"; SourceUrl = None }
        let link candidate contract = task {
            use! session = store.LightweightSessionAsync(ct)
            let! result = ContractVendors.stage writer contract DateTimeOffset.UtcNow candidate session ct
            let! _ = session.SaveChangesAsync(ct)
            return result
        }
        let! linked = link vendor source
        let linkId = Fixture.ok linked
        let! replay = link vendor source
        Fixture.equal (Ok linkId) replay
        let! unsafeLink = link { vendor with WebsiteUrl = Some "javascript:alert(1)" } source
        Fixture.equal (Error (RelationshipError.Invalid "website")) unsafeLink
        let! elsewhere = link vendor { source with SolicitationKey = "contract-two" }
        let otherLinkId = Fixture.ok elsewhere
        let log actor key id token kind text = task {
            use! session = store.LightweightSessionAsync(ct)
            let now = DateTimeOffset.UtcNow
            let! result = ContractVendors.stageActivity actor key id token now { Kind = kind; Body = text; OccurredOn = now } session ct
            let! _ = session.SaveChangesAsync(ct)
            return result
        }
        let! note = log writer source.SolicitationKey linkId "note-request" Note "Requested an estimate."
        let! call = log teammate source.SolicitationKey linkId "call-request" Call "Confirmed the service area."
        let! retry = log teammate source.SolicitationKey linkId "call-request" Call "Confirmed the service area."
        [note; call; retry] |> List.iter (Fixture.equal (Ok ()))
        let! denied = log outsider source.SolicitationKey linkId "other-request" Note "Unwanted note."
        Fixture.equal (Error RelationshipError.RecordNotFound) denied
        use! query = store.QuerySessionAsync(ct)
        let! linkedVendors = ContractVendors.read teammate source.SolicitationKey query ct
        Fixture.equal [|linkId|] (linkedVendors |> Array.map _.LinkId)
        Fixture.equal vendor.Address linkedVendors[0].Address
        let! timeline = ContractVendors.timeline teammate source.SolicitationKey linkId query ct
        Fixture.equal [|Call, 102L; Note, 101L|] (Fixture.ok timeline |> Array.map (fun item -> item.Details.Kind, item.CreatedBy))
        let! mismatch = ContractVendors.timeline teammate source.SolicitationKey otherLinkId query ct
        Fixture.equal (Error RelationshipError.RecordNotFound) mismatch
        let! otherTimeline = ContractVendors.timeline teammate "contract-two" otherLinkId query ct
        Fixture.equal [||] (Fixture.ok otherTimeline)
    }
