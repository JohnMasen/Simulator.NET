using System;
using System.Collections.Generic;
using System.Text;

namespace NuralGridTest.Core
{
    public class CellGrid
    {
        public CellGrid(int width,int height)
        {
            Width = width;
            Height = height;
        }
        public int Width { get; init; }
        public int Height { get; init; }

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
                    message=$"Output {item.Key} cannot reach any input cell";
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
            traceCellInternal(cell,result);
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
    }
}
