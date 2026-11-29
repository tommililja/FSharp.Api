namespace FSharp.Api

open Oxpecker

module Endpoints =
    open EndpointHandlers
    open Routing

    let list =
        [
            subRoute "/members" [
                GET [
                    router "" GetMembersHandler.handle
                    routefr "/{%O:guid}" (MemberId.fromGuid >> GetMemberHandler.handle)
                ]
                POST [ routeb "" RegisterMemberRequest.parse RegisterMemberHandler.handle ]
                DELETE [ routefr "/{%O:guid}" (MemberId.fromGuid >> UnregisterMemberHandler.handle) ]
            ]

            GET [
                route "/" (htmlView Docs.html)
                route "/openapi.json" (jsonBytes Docs.json)
            ]
        ]