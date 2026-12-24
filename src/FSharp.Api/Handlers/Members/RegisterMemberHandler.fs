namespace FSharp.Api

open Farse
open Farse.Operators
open Microsoft.Extensions.Logging
open NodaTime
open Orsak

type RegisterMemberRequest = {
    Email: Email
    BirthDate: LocalDate
}

module RegisterMemberRequest =
    open Parse

    let parse =
        parser {
            let! email = "email" &= refine string Email.parse
            and! birthDate = "birthDate" &= refine string LocalDate.parse
            return {
                Email = email
                BirthDate = birthDate
            }
        }

module RegisterMemberHandler =

    let private commit membr =
        transaction {
            do! Database.Members.add membr
            do! Database.Cards.add membr.Id membr.Card
        }

    let handle request =
        eff {
            let! logger = Logger.get "RegisterMemberHandler"

            do!
                request.Email
                |> Database.Members.tryGetByEmail
                |> Effect.noneOr (Conflict "Member is already registered.")

            let! membr =
                Member.register request.Email request.BirthDate
                |> Effect.changeError (function
                    | TooYoung age -> UnprocessableContent $"Members must be at least %i{age} years old."
                )

            let! _data =
                request.Email
                |> ExampleService.getData
                |> Effect.changeError (ignore >> InternalServerError)

            do! commit membr

            logger.LogInformation("Registered member {MemberId}.", MemberId.asString membr.Id)

            return CreatedAt $"/members/%s{MemberId.asString membr.Id}"
        }