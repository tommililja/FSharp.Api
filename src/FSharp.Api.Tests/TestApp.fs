namespace FSharp.Api.Tests

open System
open System.Net.Http
open System.Text
open System.Threading
open FSharp.Api
open Meziantou.Extensions.Logging.Xunit.v3
open Microsoft.AspNetCore.Hosting
open Microsoft.AspNetCore.Http
open Microsoft.AspNetCore.Mvc.Testing
open Microsoft.AspNetCore.TestHost
open Microsoft.Extensions.Configuration
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Logging
open Npgsql
open RichardSzalay.MockHttp
open Testcontainers.PostgreSql
open Xunit

type TestApp(factory:WebApplicationFactory<AppEnv>, connectionString:string, client:HttpClient, httpHandlers:MockHttpMessageHandler) =
    member _.HttpHandlers = httpHandlers

    // Api

    member _.GetMember(memberId) =
        client.GetAsync($"/members/%s{Guid.asString memberId}")

    member _.GetMembers() =
        client.GetAsync("/members")

    member _.RegisterMember(json) =
        client.PostAsync("/members", Json.asStringContent json)

    member _.RegisterMember(body) =
        client.PostAsync("/members", new StringContent(body, Encoding.UTF8, "application/json"))

    member _.UnregisterMember(memberId) =
        client.DeleteAsync($"/members/%s{Guid.asString memberId}")

    // Test data

    member _.InsertMember(member') =
        connectionString
        |> TestData.insertMember member'

    member _.InsertMembers(n) =
        connectionString
        |> TestData.insertMembers n

    interface IDisposable with
        member _.Dispose() =
            try httpHandlers.VerifyNoOutstandingExpectation()
            finally
                client.Dispose()
                factory.Dispose()

module TestApp =

    let private container =
        PostgreSqlBuilder("postgres:19")
            .WithReuse(true)
            .WithLabel("reuse-id", "fsharp-api-tests")
            .Build()

    let private start =
        lazy (
            task {
                do! container.StartAsync()
                let connectionString = container.GetConnectionString()
                do! TestData.createTables connectionString
                return connectionString
            }
        )

    let create (guidGen:GuidGen) (timeGen:TimeGen) =
        task {
            let! connectionString = start.Value

            do! TestData.resetTables connectionString

            let output = TestContext.Current.TestOutputHelper

            let provider =
                new XUnitLoggerProvider(output,
                    XUnitLoggerOptions(
                        IncludeLogLevel = true,
                        IncludeCategory = true,
                        TimestampFormat = "HH:mm:ss.fff"
                    )
                )

            let configureLogging (builder:ILoggingBuilder) =
                !builder
                    .AddProvider(provider)
                    .AddFilter("Microsoft.AspNetCore", LogLevel.Information)

            let httpHandlers = new MockHttpMessageHandler()

            let configureTestServices (services:IServiceCollection) =
                let configureProblemDetails (options:ProblemDetailsOptions) =
                    let existing = options.CustomizeProblemDetails
                    options.CustomizeProblemDetails <- (fun context ->
                        if not (isNull existing) then existing.Invoke(context)
                        context.ProblemDetails.Extensions["traceId"] <- box "test-trace-id"
                    )

                let configureEnv (x:IServiceProvider) =
                    let newGuid = GuidGen.asFn guidGen
                    let getTime = TimeGen.asFn timeGen
                    let loggerFactory = x.GetRequiredService<ILoggerFactory>()
                    let httpClientFactory = x.GetRequiredService<IHttpClientFactory>()

                    let cancellationToken =
                        x.GetRequiredService<IHttpContextAccessor>()
                            .HttpContext.RequestAborted

                    let appSettings =
                        x.GetRequiredService<IConfiguration>()
                        |> AppSettings.load

                    new AppEnv {
                        NewGuid = newGuid
                        GetTime = getTime
                        LoggerFactory = loggerFactory
                        HttpClientFactory = httpClientFactory
                        CancellationToken = cancellationToken
                        AppSettings = appSettings
                        DataSource = x.GetRequiredService<NpgsqlDataSource>()
                    }

                !httpHandlers.Fallback
                    .Throw(InvalidOperationException("No matching mock handler found."))

                !services
                    .AddSingleton<MockHttpMessageHandler>(httpHandlers)
                    .ConfigureHttpClientDefaults(fun http ->
                        !http
                            .ConfigurePrimaryHttpMessageHandler<MockHttpMessageHandler>()
                            .SetHandlerLifetime(Timeout.InfiniteTimeSpan)
                    )

                !services
                    .PostConfigure<ProblemDetailsOptions>(configureProblemDetails)
                    .AddScoped<AppEnv>(configureEnv)

            let configureAppConfiguration (config:IConfigurationBuilder) =
                !config.AddInMemoryCollection(
                    dict [
                        "ConnectionStrings:DefaultConnection", connectionString
                        "Integrations:ExampleService", "http://localhost"
                    ]
                )

            let factory =
                {
                    new WebApplicationFactory<AppEnv>() with
                        member _.ConfigureWebHost(builder) =
                            !builder
                                .ConfigureAppConfiguration(configureAppConfiguration)
                                .ConfigureLogging(configureLogging)
                                .ConfigureTestServices(configureTestServices)
                }

            let client = factory.CreateDefaultClient(new OpenApiValidationHandler(Docs.document))

            return new TestApp(factory, connectionString, client, httpHandlers)
        }