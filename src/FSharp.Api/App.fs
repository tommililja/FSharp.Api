namespace FSharp.Api

open System
open System.Net.Http
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Hosting
open Microsoft.Extensions.Logging
open NodaTime
open Npgsql
open Oxpecker

module App =

    let builder = WebApplication.CreateBuilder()

    let appSettings = lazy AppSettings.load builder.Configuration

    !builder.Services
        .AddHttpClient()
        .AddHttpContextAccessor()
        .AddProblemDetails()

    !builder.Services
        .AddNpgsqlDataSource(String.Empty, fun _ builder ->
            builder.ConnectionStringBuilder.ConnectionString <-
                appSettings.Value.ConnectionString
            !builder.UseNodaTime()
        )

    !builder.Services
        .AddScoped<AppEnv>(fun x ->
            new AppEnv {
                NewGuid = Guid.NewGuid
                GetTime = SystemClock.Instance.GetCurrentInstant
                LoggerFactory = x.GetRequiredService<ILoggerFactory>()
                HttpClientFactory = x.GetRequiredService<IHttpClientFactory>()
                CancellationToken =
                    x.GetRequiredService<IHttpContextAccessor>()
                        .HttpContext.RequestAborted
                AppSettings = appSettings.Value
                DataSource = x.GetRequiredService<NpgsqlDataSource>()
            }
        )

    let app = builder.Build()

    !appSettings.Force()

    !app
        .UseExceptionHandler()
        .UseRouting()
        .UseOxpecker(Endpoints.list)
        .Run(ApiError.notFound)

    app.Run()