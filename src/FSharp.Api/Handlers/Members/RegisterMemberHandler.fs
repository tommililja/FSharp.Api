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

    let private commit member' =
        transaction {
            do! Database.Members.add member'
            do! Database.Cards.add member'.Id member'.Card
        }

    let handle request =
        eff {
            let! logger = Logger.get "RegisterMemberHandler"

            do!
                request.Email
                |> Database.Members.tryGetByEmail
                |> Effect.noneOr (Conflict "Member is already registered.")

            let! member' =
                Member.register request.Email request.BirthDate
                |> Effect.changeError (function
                    | TooYoung age -> UnprocessableContent $"Members must be at least %i{age} years old."
                )

            let! _data =
                request.Email
                |> ExampleService.getData
                |> Effect.changeError (ignore >> InternalServerError)

            do! commit member'

            logger.LogInformation("Registered member {MemberId}.", MemberId.asString member'.Id)

            return CreatedAt $"/members/%s{MemberId.asString member'.Id}"
        }