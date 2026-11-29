namespace FSharp.Api

open System
open Microsoft.Extensions.Configuration
open Orsak

[<NoComparison>]
type Integrations = {
    ExampleService: Uri
}

[<NoComparison>]
type AppSettings = {
    ConnectionString: string
    Integrations: Integrations
}

type IAppSettings =
    abstract GetAppSettings: unit -> AppSettings

module AppSettings =

    let load (config:IConfiguration) =
        {
            ConnectionString = config.GetConnectionString("DefaultConnection")
            Integrations = {
                ExampleService = Uri(config["Integrations:ExampleService"])
            }
        }

    let get () =
        Effect.Create(fun (env:#IAppSettings) ->
            env.GetAppSettings()
        )