namespace FSharp.Api

open Microsoft.Extensions.Logging
open Orsak

module UnregisterMemberHandler =

    let handle memberId =
        eff {
            let! logger = Logger.get "UnregisterMemberHandler"

            do!
                memberId
                |> Database.Members.tryDelete
                |> Effect.someOr NotFound

            logger.LogInformation("Unregistered member {MemberId}.", MemberId.asString memberId)

            return NoContent
        }
