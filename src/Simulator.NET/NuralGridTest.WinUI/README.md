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

## Visual input simulation

Use `Signals` on a completed result, or `Signal simulation` in its replay,
to open the independent signal window. One signal window is retained per
recording. It always reconstructs the **final growth frame**, even when opened
from an earlier replay frame. Growth replay and signal simulation have separate
network instances, selections, settings, timers and frame counters. Rewinding,
stepping or closing growth replay does not clear or change the signal window.

In the signal window's `Inputs` tab, select one or more input nodes, enter finite
numeric labels, then use `Inject / restart`. The list contains every actual input
in the recorded final network and reports its count. A single visible scrollbar
provides access to the whole list; there is no fixed three-item viewport or
nested input-list scrolling. Each selected input starts at 100%
visual energy, including zero and negative numeric labels. `Signal step`
advances one visual frame; `Play signal` uses its own frame-rate control.
`Clear` removes the signal without changing input selections, entered labels,
display settings or the final network. Core values and connection weights are
never changed or used to compute visual energy.

Each input lists its completed **outgoing connection count**. A logical edge
points from the referenced input to the cell whose input list contains it,
opposite to physical growth. An input with no outgoing connections cannot
transmit to any other node. `Inject / restart` seeds frame zero; use step or
play to advance transmission.

After injection, the signal window separately reports directed downstream
reachability, cumulative nodes actually energized, cumulative active ports,
and reachable outputs. Downstream counts include processing/output nodes but
exclude input nodes. Reachability uses the final completed network and selected
injected sources, ignoring energy; cumulative delivery counts only energy at
or above the numerical cutoff. Histories reset on clear/reinjection, remain
available after exhaustion, and never prevent repeated cyclic transmission.
Warnings identify injected inputs without outgoing connections, downstream
nodes without any directed path, and reachable nodes that never became
energized before energy exhausted. A `Valid` experiment guarantees that every
output is reachable from at least one input, not necessarily from the particular
subset injected for signal playback, nor that every processing node is reachable.
Node details also distinguish reachable, ever energized, and current energy. Energy readouts
use four decimal percentage places so surviving weak signals do not round to zero.

Energy decay defaults to 20% per frame and can be set from 1% to 100%. Updates
are synchronous: each node averages the **previous frame's energy of all its
completed input ports**, counting dark inputs as zero, then multiplies by
`1 - decay / 100`. A node with no connected inputs retains its own prior energy
multiplied by the same factor; this drains the injected source energy.
Every directed connection carries its source's previous energy multiplied by
that factor, before averaging at the receiver. Port and node energies are
therefore not necessarily equal when inputs merge. Loops may transmit over
the same connection on every frame; there is no visited-node or one-use-edge
restriction. Energy below 0.000001 is zeroed. In Line highlight mode, playback
stops automatically when all node, port and output-highlight energy is exhausted. This numerical
cutoff is independent of 8-bit display brightness; propagation is not truncated
merely because a weak signal is difficult to display.

In Line highlight mode, when an output receives computed signal energy at or above the cutoff, its
**display energy is set to 100%** in that same frame. Each further reception
refreshes the flash; frames with no new signal decay it using the configured
per-frame decay. Playback continues until these highlights finish fading too.
Output flashes affect node fills, outlines and labels in both logical layouts.
They never change connection energy or feed back into the averaging calculation,
so outputs in cycles cannot replenish the network's energy. Selected-node
details distinguish display intensity from propagation energy; Core values and
weights remain unchanged. Clear and reinjection reset all output flashes.

The signal window offers grid-position and circular layouts, preserving the
input-square, processing-circle and output-triangle shapes. Signal drawing is
**fully opaque (alpha 255)**. Energy changes RGB light intensity rather than
transparency or blending with the canvas background. Each sRGB color channel is
decoded to linear light, multiplied by brightness, then encoded back to sRGB.
This changes actual luminance while keeping the signal's yellow hue.

In `Appearance`, `Display mode` selects **Line highlight** (the default, preserving
the existing energy-based rendering) or **Node highlight**. The options below
change with the selected mode; both modes share inactive-node brightness and
node radius. Switching modes preserves injection, signal frame and propagation
energy, and each mode's settings are retained for the lifetime of the window.

In **Node highlight**, connections and white path markers are hidden. Injected
inputs flash at frame zero; any node with propagation energy at or above the
cutoff flashes to 100% in that frame. Each further energized frame refreshes
the flash, including retained input energy and repeated signals in loops.
After the last activation, highlight intensity decreases linearly by
`1 / fadeFrames` per signal frame, returning exactly to inactive brightness
after `fadeFrames` frames. `Node fade duration` accepts whole numbers from 1
to 1000 and defaults to **10 frames**. Fade duration changes apply immediately
using each node's last activation frame. Fading uses signal frames, not canvas
redraws or elapsed time: pause freezes it, and step advances it once. Playback
continues after propagation ends until the visible node highlights finish;
line mode's output-energy tails do not prolong node-mode playback. Node flashes
never feed back into energy calculations. Clear and restart reset their history.

In **Line highlight**, `Boost weak signal visibility` and connection width are
available; node fade duration is shown only in Node highlight. Inactive-node
**brightness** defaults to 5%, adjustable from 0%
to 100%. `Boost weak signal visibility` defaults on and maps energy to
`sqrt(energy)` for drawing only. With it off, relative light intensity is
proportional to energy. Node brightness is
`base + (1 - base) * displayedEnergy`; connection brightness is displayed
connection energy. Fills, outlines, labels, arrowheads and port dots all use
opaque brightness-scaled colors. Every connection that has transmitted energy
also receives a 1-pixel opaque white centerline and arrowhead, independent of
brightness. These path markers remain after energy fades and reset on clear or
reinjection; connections that never transmitted remain hidden. Actual
energies, default 20% decay, averaging and propagation timing do not change.

Averaging includes dark inputs, so it can dim a signal much more than decay
alone. For example, one live input among ten produces energy 0.08 after a 20%
decay. For a processing node with a 5% base, this gives 12.6% relative light
intensity with boost off, or about 31.9% with boost on. Neither changes alpha.

Connection width can be adjusted from 0.5 to 12 pixels (default 3), and node
radius from 1 to 24 pixels (default 2). These settings and layout changes affect
only drawing, not energy, topology or signal timing. The lower pane retains
selected-cell properties, the complete weight matrix, incoming/outgoing port
weights and energies, and an all-cells selection list. Closing the main window
closes both replay and signal windows and stops their timers.
