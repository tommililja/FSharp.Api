namespace FSharp.Api

open NodaTime
open Npgsql
open NpgsqlTypes

[<AutoOpen>]
module Extensions =

    type Sql with
        static member timestamptz(instant:Instant) =
            let param = NpgsqlParameter<Instant>(
                NpgsqlDbType = NpgsqlDbType.TimestampTz,
                TypedValue = instant
            )
            SqlValue.Parameter(param)

        static member timestamptzOrNone(instant:Instant option) =
            match instant with
            | Some x -> Sql.timestamptz(x)
            | None -> Sql.dbnull

        static member date(date:LocalDate) =
            let param = NpgsqlParameter<LocalDate>(
                NpgsqlDbType = NpgsqlDbType.Date,
                TypedValue = date
            )
            SqlValue.Parameter(param)

    type RowReader with
        member this.localDate(column) =
            this.fieldValue<LocalDate>(column)

        member this.instant(column) =
            this.fieldValue<Instant>(column)

        member this.instantOrNone(column) =
            this.fieldValueOrNone<Instant>(column)