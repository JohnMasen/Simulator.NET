# Simulator.NET

## Core growth rule configuration

`CellGrid.GrowCells` accepts a non-null dictionary of scoring rules and weights
keyed by cell ID. All cells participate in scheduling; their rules, rather than
their input/processing/output role, determine whether they actively grow.

- A configured, non-empty rule sequence scores candidates and selects a target
  randomly from the highest-scoring `nextCellTopN` candidates.
- A missing cell ID, an explicitly null rule sequence, or an empty sequence creates
  stopped growth from initialization. Repeated steps do not consume energy or add
  paths or connections. These cells remain available as targets for other cells.
  A caller constructing `CellGrowth` directly gets the same disabled behavior by
  passing null or an empty sequence for `rules`.
- Random growth requires an explicit `ScoreByRandom` rule. Its scores are in [0, 1)
  and participate in weighted scoring and Top N selection like other rules.
- A non-empty rule sequence that produces no scores stops when selecting a target.

The optional step callback runs after each completed round with its one-based step
number and all growth objects, including stopped cells. It can request cancellation
before the next round. No callback runs when no round executes, including when all
cells start stopped. The callback collection is read-only, but its growth objects
are live; recordings must copy per-frame values instead of retaining those objects
as snapshots. Each call creates new growth objects, not a continuation of old paths.

The optional `onInitialized` observer runs once before any round, including when
all cells start stopped or the step limit is zero. It receives the same live growth
objects used by subsequent round callbacks, allowing recording of their initial
state without duplicating Core's growth initialization. WinUI uses this observer
and the round callback rather than maintaining its own growth scheduler.

## Core tests

`NuralGridTest.Core.Tests` targets .NET 10 and uses MSTest. It is included in
`src\Simulator.NET\Simulator.NET.sln` and can be run from Visual Studio Test Explorer
or from the repository root:

```powershell
dotnet test .\src\Simulator.NET\NuralGridTest.Core.Tests\NuralGridTest.Core.Tests.csproj
```

The tests cover direction, distance and random scoring, score transformations,
weight-grid sampling, weighted target selection, and cell-growth state, paths, and
energy. Grid-growth tests cover missing/null/empty rules, stopped targets, callback
state, cancellation, and step limits.
Normalization tests cover both `RMSNorm()` and `RMSNorm(reverse: true)`, including
negative scores, candidate order, equal scores, and empty sequences.
`CellTestData` defines one reusable multi-cell scenario; every test gets fresh cells,
input lists, and weight grids. Subsets and energy overrides supply individual cases.
Fixed scoring rules isolate growth tests from randomized direction scoring.

Randomized tests assert valid outcomes, not statistical frequencies. Direction bias
endpoints provide deterministic cases; intermediate probability thresholds need a
controllable random source before they can be tested deterministically.

Invalid aggregate rule weights, nonpositive TopN, zero score divisors, and growth
starting at the target need explicit contracts before adding regression expectations.
Extreme distance/growth coordinates also remain outside the suite because the current
integer arithmetic can overflow; extreme coordinates are covered for direction scoring.
