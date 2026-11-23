namespace FSharp.Api

open System
open System.Data
open System.Data.Common
open FSharp.Control
open Donald
open NodaTime
open Orsak

module Database =

    let private command sql param =
        eff {
            let! conn = SqlConnection.get ()
            let! token = CancellationToken.get ()
            let! transaction = SqlTransaction.get ()

            return
                conn
                |> Db.newCommand sql
                |> Db.setParams param
                |> Db.useDateTime2
                |> Db.setCancellationToken token
                |> Db.setSqlTransaction transaction
        }

    let private exec sql param =
        eff {
            let! cmd = command sql param
            return! Db.Async.exec cmd
        }

    let private trySingle sql param map =
        eff {
            let! cmd = command sql param
            return! Db.Async.querySingle map cmd
        }

    let private list sql param map =
        eff {
            let! cmd = command sql param
            return! Db.Async.query map cmd
        }

    let private stream sql param map =
        eff {
            let! dbUnit = command sql param
            let token = dbUnit.CancellationToken
            let cmd = dbUnit.Command :?> DbCommand

            let! reader = cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess, token)

            return
                taskSeq {
                    use _ = cmd
                    use reader = reader
                    while! reader.ReadAsync(token) do
                        yield map (reader :> IDataReader)
                }
        }

    module Users =

        let private reader (x:IDataReader) =
            {
                Id = x.ReadGuid "Id" |> UserId.fromGuid
                Email = x.ReadString "Email" |> Email
                BirthDate = x.ReadDateTime "BirthDate" |> LocalDate.FromDateTime
                RegisteredAt =
                    DateTime.SpecifyKind(x.ReadDateTime "RegisteredAt", DateTimeKind.Utc)
                    |> Instant.FromDateTimeUtc
            }

        let add user =
            exec
                "
                    INSERT INTO [User] (Id, Email, BirthDate, RegisteredAt)
                    VALUES (@id, @email, @birthDate, @registeredAt)
                "
                [
                    "id", sqlGuid (UserId.asGuid user.Id)
                    "email", sqlString (Email.asString user.Email)
                    "birthDate", sqlDateTime (user.BirthDate.ToDateTimeUnspecified())
                    "registeredAt", sqlDateTime (user.RegisteredAt.ToDateTimeUtc())
                ]

        let getList () =
            list
                "
                    SELECT Id, Email, BirthDate, RegisteredAt
                    FROM [User]
                    ORDER BY RegisteredAt DESC, Id DESC
                "
                []
                reader

        let getStream () =
            stream
                "
                    SELECT Id, Email, BirthDate, RegisteredAt
                    FROM [User]
                    ORDER BY RegisteredAt DESC, Id DESC
                "
                []
                reader

        let tryGet userId =
            trySingle
                "
                    SELECT Id, Email, BirthDate, RegisteredAt
                    FROM [User]
                    WHERE [Id] = @id
                "
                [
                    "id", sqlGuid (UserId.asGuid userId)
                ]
                reader

        let tryGetByEmail email =
            trySingle
                "
                    SELECT Id, Email, BirthDate, RegisteredAt
                    FROM [User]
                    WHERE [Email] = @email
                "
                [
                    "email", sqlString (Email.asString email)
                ]
                reader

        let tryDelete userId =
            trySingle
                "
                    DELETE FROM [User]
                    OUTPUT DELETED.Id
                    WHERE Id = @id
                "
                [
                    "id", sqlGuid (UserId.asGuid userId)
                ]
                ignore