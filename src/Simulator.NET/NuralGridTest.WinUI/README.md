# Neural grid experiments

Run this WinUI project from Visual Studio using the x64 configuration.

## Grid size and cell limit

Grid columns and rows each range from 2 to 500. Input and output node counts
can each reach 500, subject to the actual row count and total cell count.

The total cell count, including input and output nodes, is limited to one tenth
of the grid area: `max(1, floor(columns * rows / 10))`. For example, 40 x 30
allows 120 cells, and 500 x 500 allows 25000. The cell-count input displays the
current limit and updates whenever either grid dimension changes. If the
current count exceeds the new limit, it is reduced automatically; increasing
the grid size preserves the current count. Grids smaller than 10 positions
still allow one cell. Input/output counts retain their separate placement and
total-count validation; resizing does not silently change those counts.

New simulations enforce the same limit outside the UI. Existing recordings
are not resized or truncated, and previously saved denser grids can still be
loaded for replay and signal simulation.

## Initial weight matrix

`ModifyWeightMatrix` opens the matrix editor; matrix dimensions and individual
entries are not edited on the main screen. The default is a 10 x 10 matrix of
random floating-point values in [0, 1). Rows and columns can each range from 1
to 100, and manually entered weights must be finite values in [0, 1].

Each cell receives an independent copy of the experiment's initial matrix.
`Resize matrix` preserves overlapping coordinates and randomly fills new
entries. `Randomize 0-1` replaces all entries. Save applies the draft to future
experiments; Cancel discards it. Existing recordings are not changed.

Core assigns a connection weight when a cell finishes connecting to a target.
It randomly chooses a row in the current matrix column, then advances the
column with wraparound. Replay stores the assigned value instead of drawing
another random weight. The input-port table shows the receiver's one-based port
and matrix-column numbers.

## Growth rules and recording

WinUI configures cells and rules, then calls Core's `CellGrid.GrowCells` to run
growth. Core owns growth-object creation, parallel round scheduling, and stopping;
WinUI does not create or step growth objects. Recording observes Core's initialization
and completed-round callbacks, forwarding cancellation through the round callback.
Single-step, play, reset, and go-to-end operate on recorded frames, not a second
growth implementation.

Every node has a Core growth object. Input nodes receive no growth rules and are
stopped from initialization; processing and output nodes receive their configured
per-node scoring rules. A null or empty rule sequence disables active growth but
does not exclude the node as a target. Input positions, initial energy, roles and
appearance are unchanged.

Direction and distance scoring both use Core's rules directly. Distance scoring
favors nearer candidates using Manhattan distance; WinUI has no separate distance
scoring implementation.

Recordings select nodes by their initial growth status, not by role. Each frame
contains changes for exactly the nodes active before that round, including their
last transition to stopped. Already-stopped inputs add no frame changes; an
inputs-only experiment has zero growth frames. Frame values are copied, not stored
as references to live growth objects. Replay, reset and version-1 `.cgrid` archives
retain the existing initial stopped-input convention and file format.

## Experiment validity

A completed experiment is validated by Core's `CellGrid.Validate`; WinUI does
not apply a separate validity rule. A valid grid must satisfy all of these:

- Input nodes are in the first column and output nodes are in the last column.
- All cells have distinct positions and IDs.
- Every output node is reachable from at least one input node along completed
  logical connections, directly or through any number of intermediate nodes.
- Every input node can reach at least one output node along those connections;
  being referenced only by a dead-end branch is not sufficient.

Single-run mode retains invalid results for inspection. The result status and
its tooltip show Core's validation message for the first failed check.
Outputs fed only by disconnected nodes or cycles
are invalid, even if they have direct inputs. Cycles reachable from an input
are allowed. This is a structural check, not an energy/activation test. With
no input nodes, any output is unreachable; with no output nodes, any input is
unused. A grid with neither inputs nor outputs passes these connectivity checks.

Below `Run full simulation`, enable `Generate Until Valid` to automatically
generate fresh random networks with the same settings until the first valid
result or the retry limit. It is off by default, preserving single-run behavior.
`Maximum retries` defaults to 10 and accepts whole numbers from 0 to 1000;
retries are **in addition to the first attempt** (10 allows at most 11 attempts,
0 allows one). Invalid attempts are discarded; only the first valid result is
added to the results list with its time, connections and replay. Discarded
attempts do not consume result numbers. The status shows the current attempt.
Exhausting the limit explicitly reports that no valid network was generated and
adds no result. Cancel stops the batch without saving an incomplete result.
Previously saved results remain unchanged on exhaustion or cancellation.

## Save and load grids

Use `Save` on a completed result to write a `.cgrid` file. `Load grid` above the
results list restores it as a new result; both Replay and Signals work without
rerunning growth or drawing new random values. Loading does not change the
settings for future generated experiments or remove existing results.

A `.cgrid` file is a ZIP archive containing one UTF-8 `grid.json` entry, with
format version 1. It stores experiment settings, initial and per-cell weight
matrices, node roles/positions/directional biases, elapsed time, and all growth
frame deltas including exact connection weights and recorded values. Thus the
final grid and the original physical-growth replay are both preserved. Signal
injections and display preferences are not part of the grid file.

Loading validates the version, size, settings, IDs, positions, matrices, growth
frames and completed connections before adding a result. Connection counts and
validity are recomputed from the restored network. Invalid experimental networks
can still be saved/loaded for inspection; malformed files cannot. JSON and
archive sizes are limited to 256 MiB. ZIP entries are read directly, never
extracted. Saves write a temporary archive beside the destination, then replace
the destination only after serialization finishes. Read/write failures appear
in the existing error bar and do not replace the results list.

## Replay inspection

Select a cell in either logical diagram to show weights on its completed
incoming and outgoing connections. Dashed, in-progress connections have no
assigned weight yet. The lower pane contains selected-cell properties, the
full weight matrix, incoming ports and outgoing connections. The `All cells`
tab retains the complete node table. Both inspection windows start without a
selected node. Click empty canvas space to clear the selection and show the
no-selection placeholder. Resetting replay preserves a cleared selection.

The `Node properties` pane in both windows is collapsible and starts collapsed
to leave more room for the diagram. Logical node radius defaults to 2 pixels
in both layouts. During growth playback, the diagram and progress keep updating,
but the inspection tables and selected-node summary are frozen. They refresh
once when playback finishes or is paused; manual steps refresh immediately.

Current and next-frame values are recorded from Core's `Value` and `NextValue`
fields; the separate `Output` field is also displayed. Core currently does not
calculate signal propagation or activation values during growth, so these
fields remain at their actual initial zero values. The viewer does not invent
an evaluation rule or calculate new values during replay.

## Signal simulation

Use `Signals` on a completed result, or `Signal simulation` in its replay,
to open an independent signal window. One signal window is retained per
recording. It reconstructs the **final growth frame**, even when opened from an
earlier replay frame. Growth replay and signal simulation have separate network
instances, selections, settings, timers and frame counters.

In `Inputs`, select one or more input nodes, enter finite values within the
`float` range, configure the activation parameters and input duration, then
choose `Inject / restart`. The list contains every input in the final network
and shows its outgoing connection count. Values are actual external signals,
not labels: zero and negative values are allowed. The duration is a positive
whole number of frames, default 3. Frame zero holds the selected input values; they are
used as source outputs for exactly that many signal steps, then removed.
`Signal step` advances once and `Play signal` uses its own frame-rate control.
`Clear` removes the signal without changing the selections or settings.

All processing and output cells use a shared timed activator configuration,
with separate activation state per cell. Defaults are base voltage -0.2,
threshold 0.4, peak 1.2, delay 3 frames, enabled high threshold 0.7, rise and
fall steps 0.5, recovery step 0.1 and over-discharge 0.1. Base voltage must be
less than threshold, which must not exceed the peak. The optional high
threshold must lie between threshold and peak; it triggers immediately. Delay
is a non-negative whole number, steps must be positive, and over-discharge
must be non-negative. Configurations and input values are validated on restart;
editing them does not alter a running simulation until the next successful
restart. Invalid configurations and step failures appear in the error bar;
a step failure also pauses playback.

Updates are synchronous: each processing/output cell receives the weighted sum
of its sources' **previous-frame outputs** using the recorded connection
weights. A selected external input overrides the weighted sum at that input;
unselected inputs contribute zero. A pulse has rising, falling and recovery
phases; while active or recovering it ignores new input. The triggering step
enters the rising phase. After the input duration expires, the simulation
continues while cells remain active or signals still need processing. There is
no artificial per-frame energy decay or averaging. Directed feedback loops can
sustain oscillations indefinitely; pause or clear them manually.

The window reports directed downstream reachability, cumulative energized
nodes and ports, and reachable outputs. Reachability is structural, not a
promise of activation. Warnings identify selected inputs without outgoing
connections, unreachable downstream nodes, and reachable nodes that did not
produce a visible signal before simulation stopped. These diagnostics reset on
clear or restart. The details pane includes weights, signal intensities and
reachability; signal simulation does not modify the recorded growth network.

The signal window offers grid-position and circular layouts. Input nodes are
squares, processing nodes circles and output nodes triangles. The display is
fully opaque: signal intensity changes RGB brightness, not alpha. Displayed
intensity uses signal magnitude, clamped to 0–100%; magnitudes below 0.000001
are omitted from intensity and energized-history displays. This display cutoff
does not stop or change the signed inputs, weighted sums or activation calculations. The inactive
node brightness defaults to 5%, node radius to 2 pixels, and connection width
to 3 pixels. `Boost weak signal visibility` maps the displayed intensity to
its square root for drawing only. Thin white path markers identify connections
that have transmitted and remain until clear or restart.

`Display mode` switches between line and node highlights without restarting.
In **Node highlight**, connections are hidden and energized nodes flash to
100%, then fade linearly over the configured 1–1000 signal frames (default 10).
Repeated activation refreshes a flash; pause freezes fading and step advances
it. Playback may continue after the simulation has stopped solely to finish
this display fade. Fade and appearance settings never change signal values or
activation. Closing the main window closes both replay and signal windows and
stops their timers.
