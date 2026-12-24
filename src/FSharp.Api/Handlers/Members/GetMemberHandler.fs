namespace FSharp.Api

open Farse
open Microsoft.Extensions.Logging
open Orsak

module GetMemberHandler =

    let private getMember memberId =
        Database.trySingle
            "
                SELECT Id, Email, BirthDate, MemberSince
                FROM Member
                WHERE Id = @id
            "
            [
                "id", Param.memberId memberId
            ]
            (fun x ->
                {|
                    Id = Column.memberId "id" x
                    Email = Column.email "email" x
                    BirthDate = Column.localDate "birthdate" x
                    MemberSince = Column.instant "membersince" x
                |}
            )

    let handle memberId =
        eff {
            let! logger = Logger.get "GetMemberHandler"

            let! membr =
                getMember memberId
                |> Effect.someOr NotFound

            logger.LogInformation("Found member {MemberId}.", MemberId.asString memberId)

            let json =
                JObj [
                    "id", JStr (MemberId.asString membr.Id)
                    "email", JStr (Email.asString membr.Email)
                    "birthDate", JStr (LocalDate.as8601String membr.BirthDate)
                    "memberSince", JStr (Instant.as8601String membr.MemberSince)
                ]

            return Content json
        }