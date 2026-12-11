namespace Aero.Crm.Host

open System
open System.Collections.Concurrent
open System.Globalization
open System.Threading
open Aero.Crm.Sable.Data
open AeroDB.Sable
open Microsoft.Extensions.Configuration

type CrmTenantStores(configuration: IConfiguration) =
    let settings = configuration.GetSection("AeroCrm:Database")
    let endpoint = settings["Endpoint"]
    let username = settings["Username"]
    let password = settings["Password"]
    let stores = ConcurrentDictionary<int64, DocumentStore>()
    let gate = new SemaphoreSlim(1, 1)

    do
        match Uri.TryCreate(endpoint, UriKind.Absolute) with
        | true, uri when
            (uri.Scheme = "ws" || uri.Scheme = "wss")
            && uri.AbsolutePath = "/rpc"
            && String.IsNullOrEmpty uri.UserInfo
            && String.IsNullOrEmpty uri.Query
            && String.IsNullOrEmpty uri.Fragment -> ()
        | _ -> invalidOp "Set AeroCrm:Database:Endpoint to the authenticated SurrealDB WebSocket endpoint."
        if String.IsNullOrWhiteSpace username || String.IsNullOrWhiteSpace password then
            invalidOp "Configure the CRM database service identity."

    member _.GetAsync(tenantId: int64, ct: CancellationToken) = task {
        if tenantId <= 0L then invalidArg "tenantId" "A verified tenant is required."
        match stores.TryGetValue tenantId with
        | true, store -> return store :> IDocumentStore
        | _ ->
            do! gate.WaitAsync(ct)
            try
                match stores.TryGetValue tenantId with
                | true, store -> return store :> IDocumentStore
                | _ ->
                    let databaseNamespace = "crm_" + tenantId.ToString(CultureInfo.InvariantCulture)
                    let options =
                        StoreOptions(Endpoint = endpoint, Namespace = databaseNamespace, Database = "main",
                                     Username = username, Password = password)
                    RelationshipSchema.Configure(options)
                    let store = new DocumentStore(options)
                    try
                        do! store.InitializeAsync(ct)
                        stores[tenantId] <- store
                        return store :> IDocumentStore
                    with error ->
                        do! store.DisposeAsync().AsTask()
                        return raise error
            finally
                gate.Release() |> ignore
    }

    interface IAsyncDisposable with
        member _.DisposeAsync() =
            let dispose = task {
                try
                    for store in stores.Values do
                        do! store.DisposeAsync().AsTask()
                finally
                    gate.Dispose()
            }
            System.Threading.Tasks.ValueTask(dispose)
