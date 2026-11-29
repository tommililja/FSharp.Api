namespace FSharp.Api

open System.Data
open Donald
open Farse
open NodaTime
open Orsak

module GetMembersHandler =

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

    let private getMembers () =
        Database.stream
            "
                SELECT Id, Email, BirthDate, MemberSince
                FROM [Member]
                ORDER BY MemberSince DESC, Id DESC
            " [] reader

    let handle () =
        eff {
            let! json = getMembers ()

            return ContentStream json
        }