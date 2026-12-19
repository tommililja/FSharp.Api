namespace FSharp.Api

open System
open System.Net.Http
open Donald
open Farse
open NodaTime
open NodaTime.Text
open Npgsql
open NpgsqlTypes
open Orsak

[<AutoOpen>]
module Operators =

    let (!) = ignore

module Option =

    let asResult e = function
        | Some x -> Ok x
        | None -> Error e

module Guid =

    let create () =
        Effect.Create(fun (env:#IGuid) ->
            env.CreateGuid()
        )

    let asString (x:Guid) =
        x.ToString("N")

module Instant =

    let private timeZone = DateTimeZoneProviders.Tzdb["Europe/Stockholm"]

    let now () =
        Effect.Create(fun (env:#ITime) ->
            env.GetCurrentTime().ToUnixTimeSeconds()
            |> Instant.FromUnixTimeSeconds
        )

    let asLocalDate (instant:Instant) =
        instant.InZone(timeZone).Date

    let as8601String =
        InstantPattern.ExtendedIso.Format

module DateTime =

    let asInstant (dateTime:DateTime) =
        DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
        |> Instant.FromDateTimeUtc

module LocalDate =

    let parse str =
        match LocalDatePattern.Iso.Parse(str) with
        | result when result.Success -> Ok result.Value
        | _ -> Error "Expected 'yyyy-MM-dd' format."

    let yearsBetween (x:LocalDate) (y:LocalDate) =
        Period.Between(x, y, PeriodUnits.Years).Years

    let as8601String x =
        LocalDatePattern.Iso.Format(x)

module SqlConnection =

    let get () =
        Effect.Create(fun (env:#IDatabase) ->
            env.GetConnection()
        )

module SqlTransaction =

    let get () =
        Effect.Create(fun (env:#IDatabaseTransaction) ->
            env.GetTransaction()
        )

module Db =

    let usePostgresTypes (dbUnit:DbUnit) =
        for param in dbUnit.Command.Parameters do
            let param = param :?> NpgsqlParameter
            match param.Value with
            | :? DateTime as dateTime when dateTime.Kind = DateTimeKind.Utc -> param.NpgsqlDbType <- NpgsqlDbType.TimestampTz
            | :? DateTime -> param.NpgsqlDbType <- NpgsqlDbType.Date
            | _ -> ()
        dbUnit

module CancellationToken =

    let get () =
        Effect.Create(fun (env:#ICancellationToken) ->
            env.GetCancellationToken()
        )

module Logger =

    let get name =
        Effect.Create (fun (env:#ILogging) ->
            env.GetLogger(name)
        )

module HttpClient =

    let get () =
        Effect.Create (fun (env:#IHttpClient) ->
            env.GetHttpClient()
        )

module HttpResponseMessage =

    let parse parser token (message:HttpResponseMessage) =
        task {
            use! stream = message.Content.ReadAsStreamAsync(token)
            let! result = parser |> Parser.parseAsync stream token
            return result
        }

module Effect =

    let someOr e (effect:Effect<_, _ option, _>) =
        eff {
            let! x = effect
            let! r = Option.asResult e x
            return r
        }

    let noneOr e (effect:Effect<_, _ option, _>) =
        eff {
            let! x = effect
            return!
                match x with
                | Some _ -> Error e
                | None -> Ok ()
        }