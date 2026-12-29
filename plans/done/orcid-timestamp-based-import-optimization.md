Status: Implemented
Date: 2026-12-02

# ORCID Timestamp-Based Import Optimization

Implemented ORCID timestamp propagation and precision-safe skip logic across
profile and activity imports. Unchanged, uniquely matched items avoid domain
writes and related lookups while retaining safe insert, full-update, deletion,
missing-timestamp, and ambiguous-match behavior. All phases, including Phase 13,
were confirmed in production.

The full solution test suite passed with 521 tests.

Earlier related cleanup (2026-08 to 2026-09) removed unused navigation includes
and dead code, consolidated date saves, and loaded funding reference data in one
query.

Files touched:

- `AGENTS.md`
- `aspnetcore/src/api/Services/OrcidImportService.cs`
- `aspnetcore/src/api/Services/OrcidJsonParserService.cs`
- `aspnetcore/src/api/Services/IOrcidJsonParserService.cs`
- `aspnetcore/src/api/Models/Orcid/` timestamp-bearing models
- `aspnetcore/src/api.Tests/Services_Tests/OrcidImportServiceTest.cs`
- `aspnetcore/src/api.Tests/Services_Tests/OrcidJsonParserServiceTest.cs`
- `plans/orcid-timestamp-based-import-optimization.md`
