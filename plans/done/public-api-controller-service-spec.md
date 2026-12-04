Status: Implemented
2026-12-04

# Public API controller and service

Implemented the consent-gated `POST /api/publicapi/profile` endpoint, including request
authentication and validation, profile and controller resolution, consent checks, and public
profile-data mapping. Completion logs include the ORCID when available while excluding HETU,
the shared token, and profile data; regression coverage verifies this and exception propagation.
Focused profile-data service tests cover `forElasticsearch` visibility filtering for mapped item
types.

**Verification:** `dotnet build aspnetcore/mydata.sln --no-restore` succeeded; all 526 tests
passed.

**Files changed:** `aspnetcore/src/api/Controllers/PublicApiController.cs`,
`aspnetcore/src/api.Tests/Services_Tests/PublicApiControllerTest.cs`.
