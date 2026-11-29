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
            let! token = CancellationToken.get ()
            let! transaction = SqlTransaction.get ()

            return
                transaction.Connection
                |> Db.newCommand sql
                |> Db.setParams param
                |> Db.useDateTime2
                |> Db.setCancellationToken token
                |> Db.setTransaction transaction
        }

    let private query sql param =
        eff {
            let! conn = SqlConnection.get ()
            let! token = CancellationToken.get ()

            return
                conn
                |> Db.newCommand sql
                |> Db.setParams param
                |> Db.useDateTime2
                |> Db.setCancellationToken token
        }

    let private nonQuery sql param =
        eff {
            let! cmd = command sql param
            return! Db.Async.exec cmd
        }

    let private trySingle sql param map =
        eff {
            let! cmd = query sql param
            return! Db.Async.querySingle map cmd
        }

    let private list sql param map =
        eff {
            let! cmd = query sql param
            return! Db.Async.query map cmd
        }

    let stream sql param map =
        eff {
            let! dbUnit = query sql param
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

    module Cards =

        let read (x:IDataReader) =
            {
                Token = x.ReadGuid "CardToken"
                IssuedAt = x.ReadDateTime "CardIssuedAt" |> DateTime.asInstant
                ExpiresAt = x.ReadDateTime "CardExpiresAt" |> DateTime.asInstant
                BlockedAt = x.ReadDateTimeOption "CardBlockedAt" |> Option.map DateTime.asInstant
            }

        let add memberId card =
            nonQuery
                "
                    INSERT INTO Card (Token, MemberId, IssuedAt, ExpiresAt, BlockedAt)
                    VALUES (@token, @memberId, @issuedAt, @expiresAt, @blockedAt)
                "
                [
                    "token", sqlGuid card.Token
                    "memberId", sqlGuid (MemberId.asGuid memberId)
                    "issuedAt", sqlDateTime (card.IssuedAt.ToDateTimeUtc())
                    "expiresAt", sqlDateTime (card.ExpiresAt.ToDateTimeUtc())
                    "blockedAt", sqlDateTimeOrNull (card.BlockedAt |> Option.map _.ToDateTimeUtc())
                ]

        let update card =
            nonQuery
                "
                    UPDATE [Card]
                    SET ExpiresAt = @expiresAt,
                        BlockedAt = @blockedAt
                    WHERE Token = @token
                "
                [
                    "token", sqlGuid card.Token
                    "expiresAt", sqlDateTime (card.ExpiresAt.ToDateTimeUtc())
                    "blockedAt", sqlDateTimeOrNull (card.BlockedAt |> Option.map _.ToDateTimeUtc())
                ]

    module Members =

        let private select where =
            $"
                SELECT
                    m.Id,
                    m.Email,
                    m.BirthDate,
                    m.MemberSince,
                    c.Token AS CardToken,
                    c.IssuedAt AS CardIssuedAt,
                    c.ExpiresAt AS CardExpiresAt,
                    c.BlockedAt AS CardBlockedAt
                FROM [Member] m
                INNER JOIN Card c ON c.MemberId = m.Id
                %s{where}
            "

        let private reader (x:IDataReader) =
            {
                Id = x.ReadGuid "Id" |> MemberId.fromGuid
                Email = x.ReadString "Email" |> Email
                BirthDate = x.ReadDateTime "BirthDate" |> LocalDate.FromDateTime
                MemberSince = x.ReadDateTime "MemberSince" |> DateTime.asInstant
                Card = Cards.read x
            }

        let add member' =
            nonQuery
                "
                    INSERT INTO [Member] (Id, Email, BirthDate, MemberSince)
                    VALUES (@id, @email, @birthDate, @memberSince)
                "
                [
                    "id", sqlGuid (MemberId.asGuid member'.Id)
                    "email", sqlString (Email.asString member'.Email)
                    "birthDate", sqlDateTime (member'.BirthDate.ToDateTimeUnspecified())
                    "memberSince", sqlDateTime (member'.MemberSince.ToDateTimeUtc())
                ]

        let updateCard (existingMember:Member) =
            Cards.update existingMember.Card

        let tryGet memberId =
            trySingle
                (select "WHERE m.Id = @id")
                [
                    "id", sqlGuid (MemberId.asGuid memberId)
                ]
                reader

        let tryGetByEmail email =
            trySingle
                (select "WHERE m.Email = @email")
                [
                    "email", sqlString (Email.asString email)
                ]
                reader

        let tryDelete memberId =
            trySingle
                "
                    DELETE FROM [Member]
                    OUTPUT DELETED.Id
                    WHERE Id = @id
                "
                [
                    "id", sqlGuid (MemberId.asGuid memberId)
                ]
                ignore