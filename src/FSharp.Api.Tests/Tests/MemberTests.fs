namespace FSharp.Api.Tests

#nowarn 3391

open System.Net
open System.Net.Http
open FSharp.Api
open RichardSzalay.MockHttp
open Xunit
open Expecto.Flip
open Farse

module MemberTests =

    [<Fact>]
    let ``POST /members should register a Member and return 201 with the correct location`` () =
        task {
            let member' = TestData.member'

            use! app =
                TestApp.create
                    (GuidGen.list [ member'.Id; member'.CardToken ])
                    (TimeGen.single member'.MemberSince)

            !app.HttpHandlers
                .Expect(HttpMethod.Get, "/test")
                .WithExactQueryString($"?email=%s{member'.Email}")
                .Respond("application/json", """{ "data": "123" }""")

            let request =
                JObj [
                    "email", JStr member'.Email
                    "birthDate", JStr member'.BirthDate
                ]

            let! register = app.RegisterMember(request)
            Expect.equal "Expected equal status codes" HttpStatusCode.Created register.StatusCode

            let! getMember = app.GetMember(member'.Id)
            Expect.equal "Expected equal status codes" HttpStatusCode.OK getMember.StatusCode

            let! json = HttpResponseMessage.asJson getMember

            let expected =
                JObj [
                    "id", JStr (Guid.asString member'.Id)
                    "email", JStr member'.Email
                    "birthDate", JStr member'.BirthDate
                    "memberSince", JStr "2026-01-01T12:00:00Z"
                ]

            let actual = json |> Expect.wantOk "Expected valid JSON."

            Expect.equal "Expected equal Location headers" $"/members/%s{Guid.asString member'.Id}" (string register.Headers.Location)
            Expect.equalJson expected actual
        }

    [<Fact>]
    let ``POST /members should return 400 when the request is invalid`` () =
        task {
            let member' =
                {
                    TestData.member' with
                        Email = "invalid"
                        BirthDate = "invalid"
                }

            use! app =
                TestApp.create
                    (GuidGen.single member'.Id)
                    (TimeGen.single member'.MemberSince)

            let request =
                JObj [
                    "email", JStr member'.Email
                    "birthDate", JStr member'.BirthDate
                ]

            let! register = app.RegisterMember(request)
            let! json = HttpResponseMessage.asJson register

            let actual = json |> Expect.wantOk "Expected valid JSON."

            let expected =
                JObj [
                    "errors",
                        JObj [
                            "$.email", JStr.array id [ "Expected '^[^@\s]+@[^@\s]+\.[^@\s]+$' pattern." ]
                            "$.birthDate", JStr.array id [ "Expected 'yyyy-MM-dd' format." ]
                        ]
                    "detail", JStr "Invalid request body."
                    "instance", JStr "/members"
                    "status", JNum 400
                    "title", JStr "One or more validation errors occurred."
                    "traceId", JStr "test-trace-id"
                    "type", JStr "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                ]

            Expect.equal "Expected equal status codes" HttpStatusCode.BadRequest register.StatusCode
            Expect.equalJson expected actual
        }

    [<Fact>]
    let ``POST /members should return 400 when the JSON is invalid`` () =
        task {
            let member' = TestData.member'

            use! app =
                TestApp.create
                    (GuidGen.single member'.Id)
                    (TimeGen.single member'.MemberSince)

            let! register = app.RegisterMember("""{ "email: """)
            let! json = HttpResponseMessage.asJson register

            let actual = json |> Expect.wantOk "Expected valid JSON."

            let expected =
                JObj [
                    "detail", JStr "Invalid JSON."
                    "instance", JStr "/members"
                    "status", JNum 400
                    "title", JStr "Bad Request"
                    "traceId", JStr "test-trace-id"
                    "type", JStr "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                ]

            Expect.equal "Expected equal status codes" HttpStatusCode.BadRequest register.StatusCode
            Expect.equalJson expected actual
        }

    [<Fact>]
    let ``POST /members should return 409 when the Member is already registered`` () =
        task {
            let member' = TestData.member'

            use! app =
                TestApp.create
                    (GuidGen.single member'.Id)
                    (TimeGen.single member'.MemberSince)

            do! app.InsertMember member'

            let request =
                JObj [
                    "email", JStr member'.Email
                    "birthDate", JStr member'.BirthDate
                ]

            let! register = app.RegisterMember(request)
            let! json = HttpResponseMessage.asJson register

            let actual = json |> Expect.wantOk "Expected valid JSON."

            let expected =
                JObj [
                    "detail", JStr "Member is already registered."
                    "instance", JStr "/members"
                    "status", JNum 409
                    "title", JStr "Conflict"
                    "traceId", JStr "test-trace-id"
                    "type", JStr "https://tools.ietf.org/html/rfc9110#section-15.5.10"
                ]

            Expect.equal "Expected equal status codes" HttpStatusCode.Conflict register.StatusCode
            Expect.equalJson expected actual
        }

    [<Fact>]
    let ``POST /members should return 422 when the Member is too young`` () =
        task {
            let member' =
                {
                    TestData.member'
                        with BirthDate = "2020-01-01"
                }

            use! app =
                TestApp.create
                    (GuidGen.single member'.Id)
                    (TimeGen.single member'.MemberSince)

            !app.HttpHandlers
                .Expect(HttpMethod.Get, "/test")
                .WithExactQueryString($"?email=%s{member'.Email}")
                .Respond("application/json", """{ "data": "123" }""")

            let request =
                JObj [
                    "email", JStr member'.Email
                    "birthDate", JStr member'.BirthDate
                ]

            let! register = app.RegisterMember(request)
            let! json = HttpResponseMessage.asJson register

            let actual = json |> Expect.wantOk "Expected valid JSON."

            let expected =
                JObj [
                    "detail", JStr "Members must be at least 13 years old."
                    "instance", JStr "/members"
                    "status", JNum 422
                    "title", JStr "Unprocessable Entity"
                    "traceId", JStr "test-trace-id"
                    "type", JStr "https://tools.ietf.org/html/rfc4918#section-11.2"
                ]

            Expect.equal "Expected equal status codes" HttpStatusCode.UnprocessableContent register.StatusCode
            Expect.equalJson expected actual
        }

    [<Fact>]
    let ``GET /members should return all Members`` () =
        task {
            let member' = TestData.member'
            let members = 100

            use! app =
                TestApp.create
                    (GuidGen.single member'.Id)
                    (TimeGen.single member'.MemberSince)

            do! app.InsertMembers members

            let! getMembers = app.GetMembers()
            Expect.equal "Expected equal status codes." HttpStatusCode.OK getMembers.StatusCode

            let! json = HttpResponseMessage.asJson getMembers

            let actual = json |> Expect.wantOk "Expected valid JSON."

            let expected =
                [ 1 .. members ]
                |> List.rev
                |> JObj.array (fun n ->
                    [
                        "id", JStr (TestData.memberId n)
                        "email", JStr $"member%i{n}@domain.com"
                        "birthDate", JStr "2000-01-01"
                        "memberSince", JStr "2026-01-01T00:00:00Z"
                    ]
                )

            return Expect.equalJson expected actual
        }

    [<Fact>]
    let ``GET /members/id should return 404 when the Member is not found`` () =
        task {
            let member' = TestData.member'

            use! app =
                TestApp.create
                    (GuidGen.single member'.Id)
                    (TimeGen.single member'.MemberSince)

            let! getMember = app.GetMember(member'.Id)
            let! json = HttpResponseMessage.asJson getMember

            let actual = json |> Expect.wantOk "Expected valid JSON."

            let expected =
                JObj [
                    "detail", JStr "Resource not found."
                    "instance", JStr $"/members/%s{Guid.asString member'.Id}"
                    "status", JNum 404
                    "title", JStr "Not Found"
                    "traceId", JStr "test-trace-id"
                    "type", JStr "https://tools.ietf.org/html/rfc9110#section-15.5.5"
                ]

            Expect.equal "Expected equal status codes" HttpStatusCode.NotFound getMember.StatusCode
            Expect.equalJson expected actual
        }

    [<Fact>]
    let ``DELETE /members/id should unregister the Member and return 204`` () =
        task {
            let member' = TestData.member'

            use! app =
                TestApp.create
                    (GuidGen.single member'.Id)
                    (TimeGen.single member'.MemberSince)

            do! app.InsertMember member'

            let! unregister = app.UnregisterMember(member'.Id)
            Expect.equal "Expected equal status codes" HttpStatusCode.NoContent unregister.StatusCode

            let! getMember = app.GetMember(member'.Id)
            Expect.equal "Expected equal status codes" HttpStatusCode.NotFound getMember.StatusCode
        }

    [<Fact>]
    let ``DELETE /members/id should return 404 when the member is not found`` () =
        task {
            let member' = TestData.member'

            use! app =
                TestApp.create
                    (GuidGen.single member'.Id)
                    (TimeGen.single member'.MemberSince)

            let! unregister = app.UnregisterMember(member'.Id)
            let! json = HttpResponseMessage.asJson unregister

            let actual = json |> Expect.wantOk "Expected valid JSON."

            let expected =
                JObj [
                    "detail", JStr "Resource not found."
                    "instance", JStr $"/members/%s{Guid.asString member'.Id}"
                    "status", JNum 404
                    "title", JStr "Not Found"
                    "traceId", JStr "test-trace-id"
                    "type", JStr "https://tools.ietf.org/html/rfc9110#section-15.5.5"
                ]

            Expect.equal "Expected equal status codes" HttpStatusCode.NotFound unregister.StatusCode
            Expect.equalJson expected actual
        }