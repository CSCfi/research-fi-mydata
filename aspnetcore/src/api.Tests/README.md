# API tests

This project contains xUnit tests for the ASP.NET Core API. Tests are organized by area, with
service tests under `Services_Tests/`; shared test infrastructure and ORCID JSON fixtures are under
`Infrastructure/`.

Run the test project from the repository root:

```sh
dotnet test aspnetcore/src/api.Tests/api.Tests.csproj
```

Or run the full solution test suite:

```sh
dotnet test aspnetcore/mydata.sln
```

The test project references the API and Public API contract projects and includes in-memory
database providers for tests.
