using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;

namespace NuralGridTest.Core
{
    public enum GrowthResultEnum
    {
        Stopped,
        MaxStepsReached,
        Cancelled
    }
    public class CellGrid
    {
        public CellGrid(int width, int height)
        {
            Width = width;
            Height = height;
        }
        public int Width { get; init; }
        public int Height { get; init; }
        public delegate void CellGrowthCallback(int step, ref bool isCancel, ReadOnlyCollection<CellGrowth> growths);

        /// <summary>Input cells, these cells must at first column in the grid</summary>
        public List<Cell> InputCells { get; } = new List<Cell>();
        public List<Cell> OutputCells { get; } = new List<Cell>();
        /// <summary>
        /// Output cells, these cells must at last column in the grid
        /// </summary>
        public List<Cell> ProcessingCells { get; } = new List<Cell>();

        private IEnumerable<Cell> cells => InputCells.Concat(OutputCells).Concat(ProcessingCells);
        public bool Validate(out string message)
        {
            if (InputCells.Any(cell => cell.Position.X != 0))
            {
                message = "Input cells must be in the first column";
                return false;
            }
            if (OutputCells.Any(cell => cell.Position.X != Width - 1))
            {
                message = "Output cells must be in the last column";
                return false;
            }
            if (cells.GroupBy(cell => cell.Position).Any(group => group.Count() > 1))
            {
                message = "Two or more cells are in the same position";
                return false;
            }
            if (cells.GroupBy(cell => cell.ID).Any(group => group.Count() > 1))
            {
                message = "Two or more cells have the same ID";
                return false;
            }

            Dictionary<int, Dictionary<int, Cell>> outputsTrace = traceOutputs();


            //check if output can reach input, 
            foreach (var item in outputsTrace)
            {
                if (!InputCells.Any(x => item.Value.ContainsKey(x.ID)))
                {
                    message = $"Output {item.Key} cannot reach any input cell";
                    return false;
                }
            }

            //check if all input cells are used
            foreach (var item in InputCells)
            {
                if (!outputsTrace.Any(trace => trace.Value.ContainsKey(item.ID)))
                {
                    message = $"Input {item.ID} is not used by any output cell";
                    return false;
                }
            }

            message = "Valid";
            return true;
        }

        private Dictionary<int, Dictionary<int, Cell>> traceOutputs()
        {
            Dictionary<int, Dictionary<int, Cell>> result = new Dictionary<int, Dictionary<int, Cell>>();
            foreach (var item in OutputCells)
            {
                result.Add(item.ID, traceCell(item));
            }
            return result;
        }
        private Dictionary<int, Cell> traceCell(Cell cell)
        {
            Dictionary<int, Cell> result = new Dictionary<int, Cell>();
            traceCellInternal(cell, result);
            void traceCellInternal(Cell cell, Dictionary<int, Cell> path)
            {
                var parentCells = from c in cells
                                  join cid in cell.Inputs on c.ID equals cid
                                  select c;
                foreach (var c in parentCells)
                {
                    if (path.TryAdd(c.ID, c)) //try add to path, skip if already exists
                    {
                        //continue if source is not in path
                        traceCellInternal(c, path);
                    }

                }
            }
            return result;
        }

        /// <summary>
        /// Advances all cells with scoring rules until growth stops, the step limit is reached, or cancellation is requested.
        /// </summary>
        /// <param name="growthRules">
        /// A non-null dictionary of scoring rules and weights keyed by cell ID.
        /// Missing entries, null values, and empty sequences disable growth from initialization, but do not exclude cells as targets.
        /// Random growth requires an explicit random scoring rule.
        /// </param>
        /// <param name="nextCellTopN">The positive number of highest-scoring candidates considered when selecting a target.</param>
        /// <param name="MaxSteps">The maximum number of rounds, or null for no step limit.</param>
        /// <param name="onStep">
        /// An optional callback after each completed round, receiving the one-based step number and all growth objects.
        /// Set the cancellation flag to stop before the next round. No callback occurs if no round is executed.
        /// The collection is read-only, but its objects are live; copy values to retain a frame snapshot.
        /// </param>
        /// <param name="onInitialized">
        /// An optional observer invoked once after growth objects are created and before any round executes,
        /// including when all cells start stopped or the step limit is zero. Copy values to retain initial state.
        /// </param>
        /// <returns>The growth termination reason.</returns>
        /// <exception cref="ArgumentNullException">The rule dictionary is null.</exception>
        public GrowthResultEnum GrowCells(Dictionary<int, IEnumerable<(ICellGrowthRule rule, float weight)>?> growthRules,
            int nextCellTopN, int? MaxSteps, CellGrowthCallback? onStep = null,
            Action<ReadOnlyCollection<CellGrowth>>? onInitialized = null)
        {
            ArgumentNullException.ThrowIfNull(growthRules);
            var tmp = new List<CellGrowth>();

            foreach (var item in cells)
            {
                growthRules.TryGetValue(item.ID, out var rules);
                tmp.Add(new CellGrowth(item, cells, rules, nextCellTopN));
            }
            var cellGrowths = tmp.AsReadOnly();
            onInitialized?.Invoke(cellGrowths);

            int steps = 0;
            bool isCancel = false;
            while (!isCancel && !(steps >= MaxSteps) && cellGrowths.Any(x => x.Status != GrowthStatusEnum.Stopped))
            {
                Parallel.ForEach(cellGrowths, cellGrowth =>
                {
                    cellGrowth.Step();
                });
                steps++;
                onStep?.Invoke(steps, ref isCancel, cellGrowths);
            }
            if (isCancel)
            {
                return GrowthResultEnum.Cancelled;
            }
            if (steps >= MaxSteps)
            {
                return GrowthResultEnum.MaxStepsReached;
            }

            return GrowthResultEnum.Stopped;

        }
    }
}
