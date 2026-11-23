namespace FSharp.Api

open System
open System.Net.Http
open System.Threading.Tasks
open Microsoft.Data.SqlClient
open Microsoft.Extensions.Logging

module AppEnv =

    let create newGuid getTime
        (loggerFactory:ILoggerFactory)
        (httpClientFactory:IHttpClientFactory)
        cancellationToken appSettings =

        let sqlConnection = new SqlConnection(appSettings.ConnectionString)
        let opened =
            lazy (
                task {
                    do! sqlConnection.OpenAsync(cancellationToken)
                    return sqlConnection
                }
            )

        let rec env transaction =
            {
                new IAppEnv with
                    member _.GetSqlConnection() = opened.Force()
                    member _.GetSqlTransaction() = transaction
                    member _.CreateGuid() = newGuid ()
                    member _.GetCurrentTime() = getTime ()
                    member _.GetLogger(name) = loggerFactory.CreateLogger(name)
                    member _.GetCancellationToken() = cancellationToken
                    member _.GetHttpClient() = httpClientFactory.CreateClient()
                    member _.GetAppSettings() = appSettings

                    member _.BeginScope() =
                        match transaction with
                        | Some tx -> ValueTask<SqlTransactionScope>(Joined tx)
                        | None ->
                            ValueTask<SqlTransactionScope>(
                                task {
                                    let! conn = opened.Force()
                                    let! tx = conn.BeginTransactionAsync(cancellationToken)
                                    return Owned (tx :?> SqlTransaction)
                                }
                            )

                    member _.Grow(scope) = env (Some scope.Transaction)

                interface IDisposable with
                    member _.Dispose() =
                        sqlConnection.Dispose()

                interface IAsyncDisposable with
                    member _.DisposeAsync() =
                        sqlConnection.DisposeAsync()
            }

        env None