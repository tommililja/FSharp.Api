namespace FSharp.Api.Tests

open System
open Microsoft.Data.SqlClient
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
            use connection = new SqlConnection(connectionString)
            do! connection.OpenAsync()
            use command = connection.CreateCommand()
            command.CommandText <- sql
            let! _ = command.ExecuteNonQueryAsync()

            ()
        }

    let private toDateTime2 (instant:Instant) =
        instant.ToDateTimeUtc().ToString("s")

    let memberId (i:int) = $"00000000000000000000%012i{i}"

    let insertMember (member':TestMember) conn =
        execute conn
            $"""
                INSERT INTO [Member] (Id, Email, BirthDate, MemberSince)
                VALUES (
                    '%s{string member'.Id}',
                    '%s{member'.Email}',
                    '%s{member'.BirthDate}',
                    '%s{toDateTime2 member'.MemberSince}'
                )

                INSERT INTO Card (Token, MemberId, IssuedAt, ExpiresAt)
                VALUES (
                    '%s{string member'.CardToken}',
                    '%s{string member'.Id}',
                    '%s{toDateTime2 member'.MemberSince}',
                    '%s{toDateTime2 member'.CardExpiresAt}'
                )
            """

    let insertMembers n conn =
        execute conn
            $"
                INSERT INTO [Member] (Id, Email, BirthDate, MemberSince)
                SELECT
                    CAST(CONCAT('00000000-0000-0000-0000-', RIGHT(CONCAT('000000000000', value), 12)) AS UNIQUEIDENTIFIER),
                    CONCAT('member', value, '@domain.com'),
                    '2000-01-01',
                    '2026-01-01T00:00:00'
                FROM GENERATE_SERIES(1, %i{n})

                INSERT INTO Card (Token, MemberId, IssuedAt, ExpiresAt)
                SELECT
                    CAST(CONCAT('00000000-0000-0000-0001-', RIGHT(CONCAT('000000000000', value), 12)) AS UNIQUEIDENTIFIER),
                    CAST(CONCAT('00000000-0000-0000-0000-', RIGHT(CONCAT('000000000000', value), 12)) AS UNIQUEIDENTIFIER),
                    '2026-01-01T00:00:00',
                    '2027-01-01T00:00:00'
                FROM GENERATE_SERIES(1, %i{n})
            "

    let createTables conn =
        execute conn
            "
                DROP TABLE IF EXISTS [Card]
                DROP TABLE IF EXISTS [Member]

                CREATE TABLE [Member]
                (
                    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
                    Email NVARCHAR(255) NOT NULL,
                    BirthDate DATE NOT NULL,
                    MemberSince DATETIME2(0) NOT NULL,

                    INDEX UX_Member_Email UNIQUE (Email),
                    INDEX IX_Member_MemberSince (MemberSince, Id)
                )

                CREATE TABLE Card
                (
                    Token UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
                    MemberId UNIQUEIDENTIFIER NOT NULL,
                    IssuedAt DATETIME2(0) NOT NULL,
                    ExpiresAt DATETIME2(0) NOT NULL,
                    BlockedAt DATETIME2(0) NULL,

                    INDEX UX_Card_MemberId UNIQUE (MemberId),

                    CONSTRAINT FK_Card_Member FOREIGN KEY (MemberId)
                    REFERENCES [Member](Id) ON DELETE CASCADE
                )
            "

    let resetTables conn =
        execute conn
            "
                DELETE FROM [Member]
                DELETE FROM [Card]
            "