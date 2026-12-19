namespace FSharp.Api.Tests

open System
open Npgsql
open NodaTime

type TestMember = {
    Id: Guid
    Email: string
    BirthDate: string
    MemberSince: Instant
    CardToken: Guid
    CardExpiresAt: Instant
}

module TestData =

    let member' = {
        Id = Guid.NewGuid ()
        Email = "alice@domain.com"
        BirthDate = "2000-01-01"
        MemberSince = Instant.FromUtc(2026, 1, 1, 12, 0).PlusTicks(1234567L)
        CardToken = Guid.NewGuid ()
        CardExpiresAt = SystemClock.Instance.GetCurrentInstant() + Duration.FromDays(30)
    }

    let private execute (connectionString:string) (sql:string) =
        task {
            use connection = new NpgsqlConnection(connectionString)
            do! connection.OpenAsync()
            use command = connection.CreateCommand()
            command.CommandText <- sql
            let! _ = command.ExecuteNonQueryAsync()

            ()
        }

    let private toUtcString (instant:Instant) =
        instant.ToDateTimeUtc().ToString("s") + "Z"

    let memberId (i:int) = $"00000000000000000000%012i{i}"

    let insertMember (member':TestMember) conn =
        execute conn
            $"""
                INSERT INTO Member (Id, Email, BirthDate, MemberSince)
                VALUES (
                    '%s{string member'.Id}',
                    '%s{member'.Email}',
                    '%s{member'.BirthDate}',
                    '%s{toUtcString member'.MemberSince}'
                );

                INSERT INTO Card (Token, MemberId, IssuedAt, ExpiresAt)
                VALUES (
                    '%s{string member'.CardToken}',
                    '%s{string member'.Id}',
                    '%s{toUtcString member'.MemberSince}',
                    '%s{toUtcString member'.CardExpiresAt}'
                )
            """

    let insertMembers n conn =
        execute conn
            $"
                INSERT INTO Member (Id, Email, BirthDate, MemberSince)
                SELECT
                    CAST('00000000-0000-0000-0000-' || LPAD(value::text, 12, '0') AS UUID),
                    'member' || value || '@domain.com',
                    DATE '2000-01-01',
                    TIMESTAMPTZ '2026-01-01T00:00:00Z'
                FROM GENERATE_SERIES(1, %i{n}) AS value;

                INSERT INTO Card (Token, MemberId, IssuedAt, ExpiresAt)
                SELECT
                    CAST('00000000-0000-0000-0001-' || LPAD(value::text, 12, '0') AS UUID),
                    CAST('00000000-0000-0000-0000-' || LPAD(value::text, 12, '0') AS UUID),
                    TIMESTAMPTZ '2026-01-01T00:00:00Z',
                    TIMESTAMPTZ '2027-01-01T00:00:00Z'
                FROM GENERATE_SERIES(1, %i{n}) AS value;
            "

    let createTables conn =
        execute conn
            "
                DROP TABLE IF EXISTS Card;
                DROP TABLE IF EXISTS Member;

                CREATE TABLE Member
                (
                    Id UUID NOT NULL PRIMARY KEY,
                    Email VARCHAR(255) NOT NULL,
                    BirthDate DATE NOT NULL,
                    MemberSince TIMESTAMPTZ(0) NOT NULL
                );

                CREATE UNIQUE INDEX UX_Member_Email ON Member (Email);
                CREATE INDEX IX_Member_MemberSince ON Member (MemberSince, Id);

                CREATE TABLE Card
                (
                    Token UUID NOT NULL PRIMARY KEY,
                    MemberId UUID NOT NULL,
                    IssuedAt TIMESTAMPTZ(0) NOT NULL,
                    ExpiresAt TIMESTAMPTZ(0) NOT NULL,
                    BlockedAt TIMESTAMPTZ(0) NULL,

                    CONSTRAINT FK_Card_Member FOREIGN KEY (MemberId)
                    REFERENCES Member(Id) ON DELETE CASCADE
                );

                CREATE UNIQUE INDEX UX_Card_MemberId ON Card (MemberId);
            "

    let resetTables conn =
        execute conn
            "
                TRUNCATE TABLE Card, Member;
            "