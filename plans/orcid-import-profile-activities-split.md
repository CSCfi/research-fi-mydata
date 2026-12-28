Status: In Progress — 2026-12-28 (implemented, build and tests green; awaiting SQL Server validation)

# Split the main ORCID import into profile and activities

## Goal

Production imports time out on SQL Server for ORCID records with more than 1,500
research activities. Step 1: keep fetching the ORCID record once, but process and
persist its `person` and `activities-summary` sections in separate, smaller phases.

## What changed

- `OrcidImportService.ImportOrcidRecordJsonIntoUserProfile` keeps its signature and
  now runs:
  1. **Person phase** (`ImportOrcidPersonSection`): loads the user profile with only
     ORCID facts that reference a name, web link, researcher description, email,
     keyword or external identifier (`GetUserProfileWithOrcidPersonData`, query tag
     `Insert ORCID person data`). It reconciles and removes person items, then saves.
  2. Change tracker cleared; `AddDimDates` saves dates needed by activities; tracker
     cleared again.
  3. **Activities phase** (`ImportOrcidActivitiesSection`): loads only ORCID facts that
     reference education, affiliation, or a profile-only publication, dataset,
     research activity or funding decision (`GetUserProfileWithOrcidActivityData`,
     query tag `Insert ORCID activities data`). It reconciles and removes activity
     items, then saves.
- Each phase uses its own `OrcidImportHelper`, and its cleanup covers only its own
  item types. Matching, timestamp-skip and deletion logic is unchanged. Unused
  navigations (`DimRegisteredDataSource`, `DimFundingDecision`,
  `DimResearchActivity`, `DimTelephoneNumber`) are no longer loaded.
- `OrcidImportStatistics.CaptureChanges` now accumulates item, unchanged and
  database counts across calls, so the two per-phase captures produce one result.
  Completion log format is unchanged.
- Phases commit separately, with no wrapping transaction. This avoids one long
  transaction and conflicts with `EnableRetryOnFailure`. If the activities phase
  fails, the person data stays saved, the import is reported as failed, and the next
  import reconciles the remainder.

Files: `aspnetcore/src/api/Services/OrcidImportService.cs`,
`aspnetcore/src/api/Models/Orcid/OrcidImportStatistics.cs`,
`aspnetcore/src/api.Tests/Services_Tests/OrcidImportServiceTest.cs`, `AGENTS.md`.

## Remaining before marking Implemented

- [x] `dotnet build aspnetcore/mydata.sln` and `dotnet test aspnetcore/mydata.sln`
  (535/535 pass, including
  `Import_PersonAndActivitiesSections_AreLoadedSeparatelyAndStatisticsAccumulate`).
- [ ] Run an import of a profile with more than 1,500 activities against SQL Server
  in QA, and check timings for both tagged queries and saves.
- [ ] If the activities phase still times out, plan step 2: split
  `activities-summary` further, by activity type or in bounded batches. Never
  reconcile deletions against a partial activity snapshot.
