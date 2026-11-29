namespace FSharp.Api

open Farse
open Microsoft.Extensions.Logging
open Orsak

module GetMemberHandler =

    let handle memberId =
        eff {
            let! logger = Logger.get "GetMemberHandler"

            let! member' =
                memberId
                |> Database.Members.tryGet
                |> Effect.someOr NotFound

            logger.LogInformation("Found member {MemberId}.", MemberId.asString member'.Id)

            let json =
                JObj [
                    "id", JStr (MemberId.asString member'.Id)
                    "email", JStr (Email.asString member'.Email)
                    "birthDate", JStr (LocalDate.as8601String member'.BirthDate)
                    "memberSince", JStr (Instant.as8601String member'.MemberSince)
                ]

            return Content json
        }
