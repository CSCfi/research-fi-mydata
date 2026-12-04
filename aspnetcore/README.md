# ASP.NET Core application

This directory contains the Research.fi Mydata API solution and its related projects.

## Projects

- [`src/api/`](./src/api/README.md) is the ASP.NET Core API. It integrates with SQL Server and
  configured identity, ORCID, logging, search, and AI services.
- `src/api.Tests/` contains the API's xUnit tests.
- [`src/api.PublicApiContracts/`](./src/api.PublicApiContracts/README.md) contains the public
  profile API request and response contract types.
- [`http/`](./http/README.md) contains manual HTTP request examples.
- [`openshift/api/rahti2/`](./openshift/api/rahti2/README.md) contains OpenShift templates and the
  API container build definition.

## Requirements and commands

The projects target `net10.0`; use the .NET 10 SDK. From the repository root:

```sh
dotnet restore aspnetcore/mydata.sln
dotnet build aspnetcore/mydata.sln
dotnet test aspnetcore/mydata.sln
```

To run the API with file watching:

```sh
dotnet watch run --project aspnetcore/mydata.sln
```

The API requires environment-specific settings and external services at runtime. See the [API
configuration documentation](./src/api/README.md). Local package sources used by restore are
configured in [`nuget.config`](./nuget.config).
