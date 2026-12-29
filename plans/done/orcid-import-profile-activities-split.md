Status: Implemented — 2026-12-29

# Split the main ORCID import into profile, activities and batched works

To reduce the risk of SQL Server timeouts on very large profiles, the importer
uses one fetched ORCID record and saves person data, activity dates, and other
activities separately. Publications and datasets are saved by type in batches
of 500 put-code groups by default. A lightweight index skips eligible unchanged
works without loading their entities. Removals are determined from the full
parsed list for each work type and saved in batches.

EF tracking is cleared between sections and batches. Earlier saves remain if a
later section or batch fails, and the next import reconciles the remaining
changes. Statistics accumulate across saves without changing the completion log
format.

The local solution build and all 536 tests passed. SQL Server verification in a
deployed environment was outside this plan's scope.

Files touched:

- [OrcidImportService.cs](../../aspnetcore/src/api/Services/OrcidImportService.cs)
- [OrcidImportStatistics.cs](../../aspnetcore/src/api/Models/Orcid/OrcidImportStatistics.cs)
- [OrcidImportServiceTest.cs](../../aspnetcore/src/api.Tests/Services_Tests/OrcidImportServiceTest.cs)
- [AGENTS.md](../../AGENTS.md)
