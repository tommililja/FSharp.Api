namespace FSharp.Api

open Donald
open Farse
open Microsoft.Extensions.Logging
open NodaTime
open Orsak

module GetMemberHandler =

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
            (fun x ->
                {|
                    Id = x.ReadGuid "Id" |> MemberId.fromGuid
                    Email = x.ReadString "Email" |> Email
                    BirthDate = x.ReadDateTime "BirthDate" |> LocalDate.FromDateTime
                    MemberSince = x.ReadDateTime "MemberSince" |> DateTime.asInstant
                |}
            )

    let handle memberId =
        eff {
            let! logger = Logger.get "GetMemberHandler"

            let! member' =
                getMember memberId
                |> Effect.someOr NotFound

            logger.LogInformation("Found member {MemberId}.", MemberId.asString memberId)

            let json =
                JObj [
                    "id", JStr (member'.Id |> MemberId.asString)
                    "email", JStr (Email.asString member'.Email)
                    "birthDate", JStr (member'.BirthDate |> LocalDate.as8601String)
                    "memberSince", JStr (member'.MemberSince |> Instant.as8601String)
                ]

            return Content json
        }