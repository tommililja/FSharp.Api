namespace FSharp.Api

open System.Data
open Donald
open Farse
open Microsoft.Extensions.Logging
open NodaTime
open Orsak

module GetMemberHandler =

    let private reader (x:IDataReader) =
        JObj [
            "id", JStr (x.ReadGuid "Id" |> Guid.asString)
            "email", JStr (x.ReadString "Email")
            "birthDate", JStr (
                x.ReadDateTime "BirthDate"
                |> LocalDate.FromDateTime
                |> LocalDate.as8601String
            )
            "memberSince", JStr (
                x.ReadDateTime "MemberSince"
                |> DateTime.asInstant
                |> Instant.as8601String
            )
        ]

    let private getMember memberId =
        Database.trySingle
            "
                SELECT Id, Email, BirthDate, MemberSince
                FROM [Member]
                WHERE Id = @id
            "
            [
                "id", sqlGuid (MemberId.asGuid memberId)
            ]
            reader

    let handle memberId =
        eff {
            let! logger = Logger.get "GetMemberHandler"

            let! json =
                getMember memberId
                |> Effect.someOr NotFound

            logger.LogInformation("Found member {MemberId}.", MemberId.asString memberId)

            return Content json
        }
