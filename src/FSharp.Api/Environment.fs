namespace FSharp.Api

open System
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Microsoft.Data.SqlClient
open Microsoft.Extensions.Logging
open NodaTime
open Orsak.Scoped

type IGuid =
    abstract CreateGuid: unit -> Guid

type ITime =
    abstract GetCurrentTime: unit -> Instant

type IDatabase =
    abstract GetConnection: unit -> Task<SqlConnection>

type IDatabaseTransaction =
    abstract GetTransaction: unit -> SqlTransaction

type ICancellationToken =
    abstract GetCancellationToken: unit -> CancellationToken

type ILogging =
    abstract GetLogger: string -> ILogger

type IHttpClient =
    abstract GetHttpClient: unit -> HttpClient

[<NoComparison; NoEquality>]
type Params = {
    NewGuid: unit -> Guid
    GetTime: unit -> Instant
    LoggerFactory: ILoggerFactory
    HttpClientFactory: IHttpClientFactory
    CancellationToken: CancellationToken
    AppSettings: AppSettings
}

type SqlTransactionScope(transaction:SqlTransaction) =
    member _.Transaction = transaction

    interface CompletableScope with
        member _.Complete() =
            transaction.CommitAsync()
            |> ValueTask

        member _.DisposeAsync() =
            transaction.DisposeAsync()

[<AutoOpen>]
module TransactionBuilder =

    let transaction = CompletableScopeCreatingEffectBuilder<SqlTransactionScope>()

[<AbstractClass>]
type EnvBase(param) =

    interface IGuid with
        member _.CreateGuid() =
            param.NewGuid ()

    interface ITime with
        member _.GetCurrentTime() =
            param.GetTime ()

    interface ILogging with
        member _.GetLogger(name) =
            param.LoggerFactory.CreateLogger(name)

    interface ICancellationToken with
        member _.GetCancellationToken() =
            param.CancellationToken

    interface IHttpClient with
        member _.GetHttpClient() =
            param.HttpClientFactory.CreateClient()

    interface IAppSettings with
        member _.GetAppSettings() =
            param.AppSettings

type TransactionEnv(param, scope:SqlTransactionScope) =
    inherit EnvBase(param)

    interface IDatabaseTransaction with
        member _.GetTransaction() =
            scope.Transaction

type AppEnv(param) =
    inherit EnvBase(param)

    let connection = new SqlConnection(param.AppSettings.ConnectionString)

    let opened =
        lazy (
            task {
                do! connection.OpenAsync(param.CancellationToken)
                return connection
            }
        )

    interface IDatabase with
        member _.GetConnection() = opened.Force()

    interface IGrowsInto<SqlTransactionScope, TransactionEnv> with
        member _.BeginScope() =
            ValueTask<SqlTransactionScope>(
                task {
                    let! conn = opened.Force()
                    let! transaction = conn.BeginTransactionAsync(param.CancellationToken)
                    return SqlTransactionScope(transaction :?> SqlTransaction)
                }
            )

        member _.Grow(scope) =
            TransactionEnv(param, scope)

    interface IDisposable with
        member _.Dispose() =
            connection.Dispose()

    interface IAsyncDisposable with
        member _.DisposeAsync() =
            connection.DisposeAsync()