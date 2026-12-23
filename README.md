# FSharp.Api
> Work in progress.

This is a small, simple template and playground for experimenting with how I would like to design and build F# REST APIs while evaluating different approaches. It's also meant as an example for anyone curious about what an F# API can look like.

It might even lead to a library or two.

## Setup

Requires [.NET SDK](https://dot.net) 11.0 installed.

### FSharp.Api

The connection string needs to be specified in the [appsettings.json](https://github.com/tommililja/FSharp.Api/blob/main/src/FSharp.Api/appsettings.json) file.

The project uses [PostgreSQL](https://www.postgresql.org/) as the database.

Start the project with:

```shell
dotnet run
```

Then browse to [http://localhost:5000](http://localhost:5000).

### FSharp.Api.Tests

The test suite uses [Testcontainers](https://www.testcontainers.org/) and requires [Docker](https://www.docker.com/) to run.

Run the tests with:

```shell
dotnet test
```

## Libraries

I'm still evaluating available libraries and these are the ones I have settled on so far.

### Application

- [Farse](https://github.com/tommililja/Farse): JSON parsing and construction.
- [FSharp.Control.TaskSeq](https://github.com/fsprojects/FSharp.Control.TaskSeq): Task sequences for async streaming.
- [Microsoft.OpenApi](https://github.com/microsoft/OpenAPI.NET): OpenAPI document generation.
- [NodaTime](https://github.com/nodatime/nodatime): Date and time handling.
- [Npgsql](https://github.com/npgsql/npgsql): PostgreSQL driver for .NET.
- [Npgsql.FSharp](https://github.com/Zaid-Ajaj/Npgsql.FSharp): PostgreSQL wrapper for data access.
- [Orsak](https://github.com/johsand/Orsak): Effect system for "dependency injection" and composition.
- [Oxpecker](https://github.com/Lanayx/Oxpecker): Web framework and routing.

### Tests

- [Expecto](https://github.com/haf/expecto): Test framework and assertions.
- [JsonSchema.Net](https://github.com/json-everything/json-everything): JSON schema validation.
- [Meziantou.Extensions.Logging.Xunit.v3](https://github.com/meziantou/Meziantou.Extensions.Logging.Xunit): Routing logs to xUnit test output.
- [RichardSzalay.MockHttp](https://github.com/richardszalay/mockhttp): Mocking outgoing HTTP requests.
- [Testcontainers.PostgreSql](https://github.com/testcontainers/testcontainers-dotnet): Disposable containers for testing.
- [xunit.v3](https://github.com/xunit/xunit): Test framework and runner.