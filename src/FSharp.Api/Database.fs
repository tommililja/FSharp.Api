namespace FSharp.Api

open System.Data
open FSharp.Control
open NodaTime
open Npgsql
open Npgsql.FSharp
open Orsak

module Database =
    open type Sql

    let private props sql param =
        eff {
            let! conn = SqlConnection.get ()
            let! token = CancellationToken.get ()
            return
                conn
                |> Sql.existingConnection
                |> Sql.query sql
                |> Sql.parameters param
                |> Sql.cancellationToken token
        }

    let private nonQuery sql param =
        eff {
            let! transaction = SqlTransaction.get ()
            let! token = CancellationToken.get ()

            let props =
                transaction.Connection
                |> Sql.existingConnection
                |> Sql.query sql
                |> Sql.parameters param
                |> Sql.cancellationToken token

            do!
                Sql.executeNonQueryAsync props
                |> Task.map ignore
        }

    let trySingle sql param map =
        eff {
            let! props = props sql param
            let! rows = Sql.executeAsync map props
            return List.tryHead rows
        }

    let list sql param map =
        eff {
            let! props = props sql param
            return! Sql.executeAsync map props
        }

    let stream sql map =
        eff {
            let! conn = SqlConnection.get ()
            let! token = CancellationToken.get ()

            let cmd = new NpgsqlCommand(sql, conn)
            let! reader = cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess, token)

            return
                taskSeq {
                    use _ = cmd
                    use reader = reader
                    let row = RowReader(reader)
                    while! reader.ReadAsync(token) do
                        yield map row
                }
        }

    module Cards =

        let reader (x:RowReader) =
            {
                Token = x.uuid "cardtoken"
                IssuedAt = x.dateTime "cardissuedat" |> DateTime.asInstant
                ExpiresAt = x.dateTime "cardexpiresat" |> DateTime.asInstant
                BlockedAt = x.dateTimeOrNone "cardblockedat" |> Option.map DateTime.asInstant
            }

        let add memberId card =
            nonQuery
                "
                    INSERT INTO Card (Token, MemberId, IssuedAt, ExpiresAt, BlockedAt)
                    VALUES (@token, @memberId, @issuedAt, @expiresAt, @blockedAt)
                "
                [
                    "Token", uuid card.Token
                    "MemberId", uuid (MemberId.asGuid memberId)
                    "IssuedAt", timestamptz (card.IssuedAt.ToDateTimeUtc())
                    "ExpiresAt", timestamptz (card.ExpiresAt.ToDateTimeUtc())
                    "BlockedAt", timestamptzOrNone (card.BlockedAt |> Option.map _.ToDateTimeUtc())
                ]

        let update card =
            nonQuery
                "
                    UPDATE Card
                    SET ExpiresAt = @expiresAt,
                        BlockedAt = @blockedAt
                    WHERE Token = @token
                "
                [
                    "Token", uuid card.Token
                    "ExpiresAt", timestamptz (card.ExpiresAt.ToDateTimeUtc())
                    "BlockedAt", timestamptzOrNone (card.BlockedAt |> Option.map _.ToDateTimeUtc())
                ]

    module Members =

        let private reader (x:RowReader) =
            {
                Id = x.uuid "id" |> MemberId.fromGuid
                Email = x.string "email" |> Email
                BirthDate = x.dateTime "birthdate" |> LocalDate.FromDateTime
                MemberSince = x.dateTime "membersince" |> DateTime.asInstant
                Card = Cards.reader x
            }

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
                FROM Member m
                INNER JOIN Card c ON c.MemberId = m.Id
                %s{where}
            "

        let add member' =
            nonQuery
                "
                    INSERT INTO Member (Id, Email, BirthDate, MemberSince)
                    VALUES (@id, @email, @birthDate, @memberSince)
                "
                [
                    "Id", uuid (MemberId.asGuid member'.Id)
                    "Email", string (Email.asString member'.Email)
                    "BirthDate", date (member'.BirthDate.ToDateTimeUnspecified())
                    "MemberSince", timestamptz (member'.MemberSince.ToDateTimeUtc())
                ]

        let tryGet memberId =
            trySingle
                (select "WHERE m.Id = @id")
                [
                    "Id", uuid (MemberId.asGuid memberId)
                ]
                reader

        let tryGetByEmail email =
            trySingle
                (select "WHERE m.Email = @email")
                [
                    "Email", string (Email.asString email)
                ]
                reader

        let tryDelete memberId =
            trySingle
                "
                    DELETE FROM Member
                    WHERE Id = @id
                    RETURNING Id
                "
                [
                    "Id", uuid (MemberId.asGuid memberId)
                ]
                ignore