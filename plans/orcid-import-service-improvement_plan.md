Status: In Progress — 2026-12-29

# ORCID Import Service Improvement Plan

Completed ORCID import work is summarized in
[timestamp-based import optimization](done/orcid-timestamp-based-import-optimization.md)
and [split and works batching](done/orcid-import-profile-activities-split.md).
This plan covers only the remaining improvement with a meaningful expected gain.

## Batch date lookups

`AddDimDates` now prevents duplicate inserts for the same date tuple within a
single import. The [repeated partial date regression](../aspnetcore/src/api.Tests/Services_Tests/OrcidImportServiceTest.cs)
verifies that both date references use the same row. This protects correctness
but does not reduce the number of queries.

`AddDimDates` runs on every main import and queries `DimDates` twice (start and
end date) for every education, employment, funding and research activity,
including research activities parsed from works. These queries run before the
timestamp checks, so even an unchanged reimport performs them. The activities
phase then queries the same dates again for each item that is not skipped.

Replace per-item queries with lookups of the distinct date tuples, loaded in
bounded batches, and reuse the results in the activities phase where practical.

- Preserve the current date representation, including partial and missing
  dates, and handle repeated tuples within the same import.
- Preserve existing-row selection if the database contains duplicate date
  tuples; do not assume dictionary keys are unique without verifying it.
- Account for SQL Server query and parameter limits; avoid loading an
  unbounded number of date rows.
- Dates are saved and the change tracker is cleared before activities are
  loaded. Reused dates must be treated as existing rows when assigned to new
  graphs, not inserted again. Earlier untracked date entities were rejected
  because they caused duplicate inserts.
- Preserve the public `AddDimDates` entry point, the date save boundary and
  `OrcidImportStatistics` accounting.

## Validation

1. Add focused tests for new, changed and unchanged imports, repeated and
   partial dates, and dates created earlier in the same import.
2. Measure date query counts for representative initial and unchanged imports.
3. Run the full solution build and tests. Validate against SQL Server, as the
   change depends on provider query translation and tracking behavior.
