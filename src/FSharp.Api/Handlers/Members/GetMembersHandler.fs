namespace FSharp.Api

open Donald
open FSharp.Control
open Farse
open NodaTime
open Orsak

module GetMembersHandler =

    let private getMembers () =
        Database.stream
            "
                SELECT Id, Email, BirthDate, MemberSince
                FROM [Member]
                ORDER BY MemberSince DESC, Id DESC
            "
            []
            (fun x ->
                {|
                    Id = x.ReadGuid "Id" |> MemberId.fromGuid
                    Email = x.ReadString "Email" |> Email
                    BirthDate = x.ReadDateTime "BirthDate" |> LocalDate.FromDateTime
                    MemberSince = x.ReadDateTime "MemberSince" |> DateTime.asInstant
                |}
            )

    let handle () =
        eff {
            let! members = getMembers ()

            let json =
                members
                |> TaskSeq.map (fun m ->
                    JObj [
                        "id", JStr (MemberId.asString m.Id)
                        "email", JStr (Email.asString m.Email)
                        "birthDate", JStr (LocalDate.as8601String m.BirthDate)
                        "memberSince", JStr (Instant.as8601String m.MemberSince)
                    ]
                )

            return ContentStream json
        }