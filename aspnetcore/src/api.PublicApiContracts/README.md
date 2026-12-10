# CSC.ResearchFi.Mydata.PublicApiContracts

Request/response contract types for the Research.fi Mydata Public API profile endpoint
(`POST /api/publicapi/profile` in the Mydata API). The Mydata API is the source of truth for the
contract; this package carries the plain data types, with no dependency on EF Core, ASP.NET Core,
or other parts of the API.

## Profile data contract

The public profile response models follow schema version 1.0.7, included in
`JsonSchema/Research.fi - profile API end point.schema.json`. The package version is maintained separately in `api.PublicApiContracts.csproj`.

For granted funding, the response uses the EUR amount when available; otherwise it uses the
funding decision's original amount and currency. An amount of `-1` denotes missing data, while
zero is retained. An unknown original currency is omitted.

## Consuming this package

When serialized with System.Text.Json, `PersonProfileData` and its nested contract types omit
null-valued properties. Non-null values, including empty objects, empty arrays, and zeroes,
are retained. For example, a language variant with no translations is serialized as `{}`.

There is currently no NuGet feed for this package. To consume it:

1. In the Mydata API repository, run:
   ```
   dotnet pack aspnetcore/src/api.PublicApiContracts/api.PublicApiContracts.csproj -c Release
   ```
2. Copy the produced `.nupkg` (under `aspnetcore/src/api.PublicApiContracts/bin/Release/`) into a
   local package source in the Public API app's repository.
3. Reference `CSC.ResearchFi.Mydata.PublicApiContracts` at the version printed in the `.nupkg`
   filename from the Public API app's project.

Bump `<Version>` in `api.PublicApiContracts.csproj` manually whenever the contract changes. Use
semantic versioning as a guideline: a patch version for backwards-compatible additions and a
minor or major version for breaking changes.

After bumping the version, re-run `dotnet pack` and hand off the newly versioned `.nupkg` as
described above.
