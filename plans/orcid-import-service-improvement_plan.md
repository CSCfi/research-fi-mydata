Status: In Progress — 2026-12-02

# ORCID Import Service Improvement Plan

Improve the remaining import costs and maintainability without changing existing
import behavior. The timestamp-based optimization is complete; see its
[summary](done/orcid-timestamp-based-import-optimization.md). Do not reimplement
timestamp propagation or unchanged-item skipping here.

The production-timeout first step is tracked separately in the
[profile and activities split plan](orcid-import-profile-activities-split.md).
Recheck date preparation and tracker assumptions below after that split lands.

## Current status

- Original Phases 0 and 1 are complete: unused navigation includes and dead code
  were removed, date saves were consolidated, and funding reference data is
  fetched in one query. Funding reference data is now loaded lazily when needed.
- The main import skips date and organization lookups for eligible unchanged
  items. `AddDimDates` still parses sections and queries dates before those
  checks, however. The main import parses those sections again and performs
  date and organization lookups for items that are not skipped.
- Research activity reference data is still queried for each new activity.
- The previous proposal to use untracked date entities in the main import was
  dropped: attaching them through new entity graphs can cause duplicate inserts.

Remaining work below retains the original phase numbers. Estimated query savings
depend on the mix of new, changed, and unchanged items; measure them rather than
relying on the old pre-optimization estimates.

## Phase 2 — Reduce duplicate parsing

Reuse parsed education, employment, funding and research-activity data between
`AddDimDates` and the main import. Preserve the existing public `AddDimDates`
entry point used by tests and the `IOrcidImportService` API.

`GetWorks(..., processOnlyResearchActivities: true)` and the full `GetWorks`
call do not necessarily select the same summary from a mixed group, and a
malformed publication or dataset can affect the full parse differently. Do not
replace one with the other without preserving their selection and error
behavior. Aim to avoid duplicated parsing where safe; verify work parsing and
per-section error logging before consolidating it.

Keep the current ability to release large parsed lists when no longer needed;
measure peak memory as well as parsing time on a large profile.

## Phases 3 and 4 — Batch date lookups

Replace per-date queries in `AddDimDates` with a bounded batch lookup and reuse
the results in the main import where practical. The main import currently
clears the change tracker after `AddDimDates`; account for that boundary so date
entities assigned to new graphs are tracked as existing, not inserted again.

- Preserve the current date representation, including partial and missing
  dates, and handle repeated tuples within the same import.
- Preserve existing-row selection semantics if the database contains duplicate
  date tuples; do not assume dictionary keys are unique without verifying it.
- Avoid loading an unbounded number of date rows merely to save round trips.
  Account for SQL Server query/parameter limits and measure memory and query
  counts with representative profiles.
- Preserve the date-save boundary and `OrcidImportStatistics` accounting unless
  a separately reviewed change explicitly changes them.
- Do not add main-body date queries for unchanged items just to populate a
  cache. Verify both unchanged and changed/new import paths.

Phase 4 depends on the date lookup design in Phase 3 and benefits from Phase 2.
They may be delivered together if that is simpler.

## Phase 5 — Cache organization lookups per import

Cache repeated disambiguation lookups across employment, funding, and research
activity processing for items that require processing. Keep the cache local to
one import and preserve the organization service's source mapping, ROR
normalization, null/empty handling and not-found behavior. Do not move lookups
ahead of unchanged-item checks.

Test repeated identifiers, different sources, not-found results and unchanged
items; verify both query reduction and the resulting organization links.

## Phase 6 — Reuse research activity reference data

Avoid querying the same research activity reference data for every new item.
Use a lazy per-import lookup or cache so an import with no new research
activities does not add a query. Preserve existing behavior for missing or
duplicate code values and do not assume uniqueness without verifying it.

Test multiple new activities with repeated and different types, and an
unchanged-only import.

## Phase 7 — Focused structural refactoring

Consider extracting per-entity processing from the large import method after
the performance changes are measured and stable. Keep changes incremental and
preserve processing order, removal bookkeeping, exception handling, statistics,
tracker behavior and timestamp skip semantics. Extract a shared removal helper
only if the different cleanup paths can be preserved clearly; do not introduce
one solely to reduce line count.

## Validation for each phase

1. Add focused regression tests for changed behavior, including the relevant
   new, changed, unchanged, missing-timestamp, ambiguous-match and deletion
   paths; retain existing parser and import tests.
2. Verify SQL `datetime` precision comparisons, processed-ID bookkeeping and
   import statistics remain unchanged. Preserve logging and failure isolation
   for malformed sections.
3. Measure query counts and, where relevant, peak memory for representative
   initial, unchanged and mixed imports. Compare persisted profile state and
   relationships against the current behavior.
4. Run the relevant tests and the full solution build and test suite. Validate
   against SQL Server or a development environment when changes depend on
   provider-specific query translation, tracking or date behavior.
