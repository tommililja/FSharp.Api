namespace FSharp.Api

open System
open System.Text.RegularExpressions
open NodaTime
open Orsak

type AggregateId = AggregateId of Guid

module AggregateId =

    let asGuid (AggregateId x) = x

    let asString (AggregateId x) =
        Guid.asString x

type MemberId = MemberId of AggregateId

module MemberId =

    let fromGuid = AggregateId >> MemberId

    let asGuid (MemberId x) =
        AggregateId.asGuid x

    let asString (MemberId x) =
        AggregateId.asString x

type Email = Email of string

module Email =

    let private emailRegex =
        Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled)

    let parse (str:string) =
        if emailRegex.IsMatch(str)
        then Ok (Email str)
        else Error $"Expected '%s{string emailRegex}' pattern."

    let asString (Email x) = x

type CardError =
    | CardBlocked
    | CardExpired

type CardStatus =
    | Active
    | Expired of Instant
    | Blocked of Instant

type Card = {
    Token: Guid
    IssuedAt: Instant
    ExpiresAt: Instant
    BlockedAt: Instant option
}

type Member = {
    Id: MemberId
    Email: Email
    BirthDate: LocalDate
    MemberSince: Instant
    Card: Card
}

module Card =

    let private validity =
        Duration.FromDays 365

    let private statusAt now card =
        match card.BlockedAt with
        | Some time -> Blocked time
        | None when now >= card.ExpiresAt -> Expired card.ExpiresAt
        | None -> Active

    let issue issuedAt =
        eff {
            let! token = Guid.create ()

            return {
                Token = token
                IssuedAt = issuedAt
                ExpiresAt = issuedAt + validity
                BlockedAt = None
            }
        }

    let status card =
        eff {
            let! now = Instant.now ()
            return statusAt now card
        }

    let isValid card =
        eff {
            let! status = status card
            return status = Active
        }

    let block card =
        eff {
            let! now = Instant.now ()
            match statusAt now card with
            | Blocked _ -> return! Error CardBlocked
            | Active | Expired _ -> return { card with BlockedAt = Some now }
        }

    let expire card =
        eff {
            let! now = Instant.now ()
            match statusAt now card with
            | Blocked _ -> return! Error CardBlocked
            | Expired _ -> return! Error CardExpired
            | Active -> return { card with ExpiresAt = now }
        }

    let renew card =
        eff {
            let! now = Instant.now ()
            match statusAt now card with
            | Blocked _ -> return! Error CardBlocked
            | Active | Expired _ -> return { card with ExpiresAt = now + validity }
        }

type RegistrationError =
    | TooYoung of minimumAge:int

module Member =

    [<Literal>]
    let MinimumAge = 13

    let private ageAt now birthDate =
        now
        |> Instant.asLocalDate
        |> LocalDate.yearsBetween birthDate

    let register email birthDate =
        eff {
            let! now = Instant.now ()

            if ageAt now birthDate < MinimumAge then
                do! Error (TooYoung MinimumAge)

            let! memberId = Guid.create ()
            let! card = Card.issue now

            return {
                Id = MemberId.fromGuid memberId
                Email = email
                BirthDate = birthDate
                MemberSince = now
                Card = card
            }
        }