namespace FSharp.Api

open System
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Microsoft.Data.SqlClient
open Microsoft.Extensions.Configuration
open Microsoft.Extensions.Logging
open NodaTime
open Orsak
open Orsak.Scoped

[<NoComparison>]
type Integrations = {
    ExampleService: Uri
}

[<NoComparison>]
type AppSettings = {
    ConnectionString: string
    Integrations: Integrations
}

type IAppSettings =
    abstract GetAppSettings: unit -> AppSettings

module AppSettings =

    let load (config:IConfiguration) =
        {
            ConnectionString = config.GetConnectionString("DefaultConnection")
            Integrations = {
                ExampleService = Uri(config["Integrations:ExampleService"])
            }
        }

    let get () =
        Effect.Create(fun (env:#IAppSettings) ->
            env.GetAppSettings()
        )

[<NoComparison>]
type SqlTransactionScope =
    | Owned of SqlTransaction
    | Joined of SqlTransaction

    member this.Transaction =
        match this with
        | Owned tx | Joined tx -> tx

    interface CompletableScope with
        member this.Complete() =
            match this with
            | Owned tx -> ValueTask(tx.CommitAsync())
            | Joined _ -> ValueTask()

        member this.DisposeAsync() =
            match this with
            | Owned tx -> tx.DisposeAsync()
            | Joined _ -> ValueTask()

type IGuid =
    abstract CreateGuid: unit -> Guid

type IInstant =
    abstract GetCurrentTime: unit -> Instant

type IDatabase =
    abstract GetSqlConnection: unit -> Task<SqlConnection>
    abstract GetSqlTransaction: unit -> SqlTransaction option

type ICancellationToken =
    abstract GetCancellationToken: unit -> CancellationToken

type ILogging =
    abstract GetLogger: string -> ILogger

type IHttpClient =
    abstract GetHttpClient: unit -> HttpClient

type IAppEnv =
    inherit IGuid
    inherit IInstant
    inherit ILogging
    inherit IDatabase
    inherit ICancellationToken
    inherit IHttpClient
    inherit IAppSettings
    inherit IGrowsInto<SqlTransactionScope, IAppEnv>