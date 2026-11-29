namespace FSharp.Api

open System.Collections.Generic
open System.Net.Http
open Microsoft.OpenApi

module MemberPaths =

    let private guidSchema =
        OpenApiSchema(
            Type = JsonSchemaType.String,
            Pattern = "^[0-9a-f]{32}$",
            Description = "Guid",
            Examples = OpenApi.examples [ "fd0a0dc373e04a749aa0df860f6bf78f" ]
        )

    let private emailSchema =
        OpenApiSchema(
            Type = JsonSchemaType.String,
            Pattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
            Description = "Email",
            Examples = OpenApi.examples [ "alice@domain.com" ]
        )

    let private dateSchema description =
        OpenApiSchema(
            Type = JsonSchemaType.String,
            Format = "date",
            Pattern = @"^[0-9]{4}-[0-9]{2}-[0-9]{2}$",
            Description = description,
            Examples = OpenApi.examples [ "2026-01-01" ]
        )

    let private dateTimeSchema description =
        OpenApiSchema(
            Type = JsonSchemaType.String,
            Format = "date-time",
            Pattern = @"^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z$",
            Description = description,
            Examples = OpenApi.examples [ "2026-01-01T12:00:00Z" ]
        )

    let private memberIdParam =
        OpenApiParameter(
            Name = "id",
            In = ParameterLocation.Path,
            Required = true,
            Schema = guidSchema
        )

    let private memberSchema =
        OpenApiSchema(
            Type = JsonSchemaType.Object,
            Required = HashSet [ "id"; "email"; "birthDate"; "memberSince" ],
            AdditionalPropertiesAllowed = false,
            Properties = dict [
                "id", guidSchema
                "email", emailSchema
                "birthDate", dateSchema "Birth date (ISO 8601, yyyy-MM-dd)"
                "memberSince", dateTimeSchema "Registration time (ISO 8601, UTC)"
            ]
        )

    let registerMember =
        OpenApiOperation (
            Summary = "Register member",
            Description = "Registers a member.",
            RequestBody =
                OpenApi.jsonRequest
                    (OpenApiSchema (
                        Type = JsonSchemaType.Object,
                        Required = HashSet([ "email"; "birthDate" ]),
                        Properties = dict [
                            "email", emailSchema
                            "birthDate", dateSchema "Birth date (ISO 8601, yyyy-MM-dd)"
                        ]
                    )),
            Responses =
                OpenApi.responses [
                    "201", OpenApiResponse(
                        Description = "Member registered.",
                        Headers = OpenApi.headers [
                            "Location", OpenApiHeader(
                                Description = "URL of the registered member.",
                                Schema = OpenApiSchema(Type = JsonSchemaType.String)
                            )
                        ])
                    "400", OpenApi.validationProblemJsonResponse "Invalid request body."
                    "409", OpenApi.problemJsonResponse "Member already registered."
                    "422", OpenApi.problemJsonResponse "Member is too young."
                ],
            Tags = OpenApi.tagRefs [ "Members" ]
        )

    let getMember =
        OpenApiOperation (
            Summary = "Get member",
            Description = "Gets a member by id.",
            Parameters =
                OpenApi.parameters [
                    memberIdParam
                ],
            Responses =
                OpenApi.responses [
                    "200", OpenApi.jsonResponse "The member." memberSchema
                    "404", OpenApi.problemJsonResponse "Member not found."
                ],
            Tags = OpenApi.tagRefs [ "Members" ]
        )

    let getMembers =
        OpenApiOperation(
            Summary = "Get members",
            Description = "Gets all members.",
            Responses =
                OpenApi.responses [
                    "200",
                        OpenApi.jsonResponse "All members."
                            (OpenApiSchema(Type = JsonSchemaType.Array, Items = memberSchema))
                ],
            Tags = OpenApi.tagRefs [ "Members" ]
        )

    let unregisterMember =
        OpenApiOperation (
            Summary = "Unregister member",
            Description = "Unregisters a member by id.",
            Parameters =
                OpenApi.parameters [
                    memberIdParam
                ],
            Responses =
                OpenApi.responses [
                    "204", OpenApiResponse(Description = "Member unregistered.")
                    "404", OpenApi.problemJsonResponse "Member not found."
                ],
            Tags = OpenApi.tagRefs [ "Members" ]
        )

    let paths =
        [
            "/members", OpenApi.pathItem [
                HttpMethod.Get, getMembers
                HttpMethod.Post, registerMember
            ]
            "/members/{id}", OpenApi.pathItem [
                HttpMethod.Get, getMember
                HttpMethod.Delete, unregisterMember
            ]
        ]