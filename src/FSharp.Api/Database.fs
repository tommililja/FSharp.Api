namespace FSharp.Api

open System.Data
open FSharp.Control
open NodaTime
open Npgsql
open Npgsql.FSharp
open NpgsqlTypes
open Orsak

module Param =

    let guid = Sql.uuid

    let string = Sql.string

    let localDate (date:LocalDate) =
        let param = NpgsqlParameter<LocalDate>(
            NpgsqlDbType = NpgsqlDbType.Date,
            TypedValue = date
        )
        SqlValue.Parameter(param)

    let instant (instant:Instant) =
        let param = NpgsqlParameter<Instant>(
            NpgsqlDbType = NpgsqlDbType.TimestampTz,
            TypedValue = instant
        )
        SqlValue.Parameter(param)

    let instantOrNone (value:Instant option) =
        match value with
        | Some x -> instant x
        | None -> Sql.dbnull

    // Domain

    let aggregateId = AggregateId.asGuid >> guid

    let memberId (MemberId id) = aggregateId id

    let email = Email.asString >> string

module Column =

    let guid column (row:RowReader) =
        row.uuid(column)

    let string column (row:RowReader) =
        row.string(column)

    let localDate column (row:RowReader) =
        row.fieldValue<LocalDate>(column)

    let instant column (row:RowReader) =
        row.fieldValue<Instant>(column)

    let instantOrNone column (row:RowReader) =
        row.fieldValueOrNone<Instant>(column)

    // Domain

    let aggregateId = guid >>> AggregateId

    let memberId = aggregateId >>> MemberId

    let email = string >>> Email

module Database =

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
            let! transaction = DbTransaction.get ()
            let! token = CancellationToken.get ()

            let props =
                transaction.Connection
                |> Sql.existingConnection
                |> Sql.query sql
                |> Sql.parameters param
                |> Sql.cancellationToken token

            do!
                props
                |> Sql.executeNonQueryAsync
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
                Token = Column.guid "cardtoken" x
                IssuedAt = Column.instant "cardissuedat" x
                ExpiresAt = Column.instant "cardexpiresat" x
                BlockedAt = Column.instantOrNone "cardblockedat" x
            }

        let add memberId card =
            nonQuery
                "
                    INSERT INTO Card (Token, MemberId, IssuedAt, ExpiresAt, BlockedAt)
                    VALUES (@token, @memberId, @issuedAt, @expiresAt, @blockedAt)
                "
                [
                    "Token", Param.guid card.Token
                    "MemberId", Param.memberId memberId
                    "IssuedAt", Param.instant card.IssuedAt
                    "ExpiresAt", Param.instant card.ExpiresAt
                    "BlockedAt", Param.instantOrNone card.BlockedAt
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
                    "Token", Param.guid card.Token
                    "ExpiresAt", Param.instant card.ExpiresAt
                    "BlockedAt", Param.instantOrNone card.BlockedAt
                ]

    module Members =

        let private reader (x:RowReader) =
            {
                Id = Column.memberId "id" x
                Email = Column.email "email" x
                BirthDate = Column.localDate "birthdate" x
                MemberSince = Column.instant "membersince" x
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

        let add membr =
            nonQuery
                "
                    INSERT INTO Member (Id, Email, BirthDate, MemberSince)
                    VALUES (@id, @email, @birthDate, @memberSince)
                "
                [
                    "Id", Param.memberId membr.Id
                    "Email", Param.email membr.Email
                    "BirthDate", Param.localDate membr.BirthDate
                    "MemberSince", Param.instant membr.MemberSince
                ]

        let tryGet memberId =
            trySingle
                (select "WHERE m.Id = @id")
                [
                    "Id", Param.memberId memberId
                ]
                reader

        let tryGetByEmail email =
            trySingle
                (select "WHERE m.Email = @email")
                [
                    "Email", Param.email email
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
                    "Id", Param.memberId memberId
                ]
                ignore