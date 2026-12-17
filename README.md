# Simulator.NET

## Core tests

`NuralGridTest.Core.Tests` targets .NET 10 and uses MSTest. It is included in
`src\Simulator.NET\Simulator.NET.sln` and can be run from Visual Studio Test Explorer
or from the repository root:

```powershell
dotnet test .\src\Simulator.NET\NuralGridTest.Core.Tests\NuralGridTest.Core.Tests.csproj
```

The tests cover direction and distance scoring, score transformations, weight-grid
sampling, weighted target selection, and cell-growth state, paths, and energy.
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
