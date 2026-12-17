using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

namespace NuralGridTest.Core
{
    public enum GrowthStatusEnum
    {
        LookingForNextCell,
        Growing,
        Stopped
    }


    /// <summary>
    /// Manages the growth of a cell toward selected target cells.
    /// </summary>
    /// <param name="cell">The cell to grow.</param>
    /// <param name="cells">The cells available as growth targets.</param>
    /// <param name="rules">The rules used to evaluate potential growth targets.</param>
    /// <param name="nextCellTopN">The number of candidate cells considered when selecting the next target. value must larger then 0</param>
    public class CellGrowth(Cell cell, IEnumerable<Cell> cells, IEnumerable<(ICellGrowthRule rule,float weight)> rules, int nextCellTopN = 1)
    {
        public GrowthStatusEnum Status { get; private set; } = GrowthStatusEnum.LookingForNextCell;
        public List<Point> ConnectorPoints { get; } = new List<Point>();
        public int NextCell { get; private set; }
        IEnumerable<Cell> otherCells = cells.Where(x => x.ID != cell.ID && ! cell.Inputs.Contains(x.ID));
        private bool newGrow = true;
        public void Step()
        {
            switch (Status)
            {
                case GrowthStatusEnum.LookingForNextCell:
                    if (otherCells.Any() && cell.GrowthEnergy>0 && (NextCell = findNextCell())!=-1)
                    {
                        //NextCell = findNextCell();
                        //if (NextCell==-1)// cannot find valid cell to grow
                        //{
                        //    Status = GrowthStatusEnum.Stopped;
                        //}
                        newGrow = true;
                        Status = GrowthStatusEnum.Growing;
                    }
                    else
                    {
                        Status = GrowthStatusEnum.Stopped;
                    }
                    
                    break;
                case GrowthStatusEnum.Growing:
                    if (cell.GrowthEnergy > 0)
                    {
                        if (growCell())
                        {
                            Status = GrowthStatusEnum.LookingForNextCell;
                            cell.Inputs.Add(NextCell);
                            cell.InputWeights.Add(cell.Weights.GetWeight());
                        }
                    }
                    else
                    {
                        Status = GrowthStatusEnum.Stopped;
                    }
                    break;
                case GrowthStatusEnum.Stopped:
                    break;
                default:
                    break;
            }
        }

        /// <summary>
        /// Attempts to grow a cell.
        /// </summary>
        /// <returns><see langword="true"/> if the cell grows successfully; otherwise, <see langword="false"/>.</returns>
        /// <exception cref="NotImplementedException">The method is not implemented.</exception>
        private bool growCell()
        {
            var targetCell = cells.Single(x => x.ID == NextCell);
            Point startPosition;

            if (newGrow)
            {
                if (ConnectorPoints.Count == 0)
                {
                    //first growth point, use the center of the cell as the starting position
                    startPosition = cell.Position;
                }
                else
                {
                    //pick a random point from the existing connector points as the starting position
                    startPosition = ConnectorPoints[Random.Shared.Next(ConnectorPoints.Count())];
                }
                newGrow = false;
            }
            else
            {
                startPosition = ConnectorPoints.Last();
            }


            Point nextPoint;
            if (startPosition.X != targetCell.Position.X && startPosition.Y != targetCell.Position.Y)
            {
                //pick a random position to grow if both X and Y are not aligned with the target cell
                if (Random.Shared.Next(2) > 0)
                {
                    nextPoint = new Point(startPosition.X + Math.Sign(targetCell.Position.X - startPosition.X), startPosition.Y);
                }
                else
                {
                    nextPoint = new Point(startPosition.X, startPosition.Y + Math.Sign(targetCell.Position.Y - startPosition.Y));
                }
            }
            else if (startPosition.X != targetCell.Position.X)
            {
                nextPoint = new Point(startPosition.X + Math.Sign(targetCell.Position.X - startPosition.X), startPosition.Y);
            }
            else
            {
                nextPoint = new Point(startPosition.X, startPosition.Y + Math.Sign(targetCell.Position.Y - startPosition.Y));
            }
            ConnectorPoints.Add(nextPoint);
            cell.GrowthEnergy--;
            if (nextPoint == targetCell.Position)
            {
                return true;
            }
            else
            {
                return false;
            }


        }


        private int findNextCell()
        {
            List<CellGrowthData> scores = new List<CellGrowthData>();
            if (rules != null)
            {
                var totalWeight = rules.Sum(x => x.weight);
                foreach (var item in rules)
                {
                    scores.AddRange(item.rule.Execute(cell, otherCells).MultiplyWeight(item.weight/totalWeight));
                }
                if (scores.Count()==0)
                {
                    return -1;//no valid cell found
                }
                var selectedItems = from item in scores
                                    group item by item.CellID into g
                                    select new CellGrowthData(g.Key, g.Sum(x => x.Weight));
                var topItems = from item in selectedItems
                               orderby item.Weight descending
                               select item;
                var r = Random.Shared.Next(Math.Min(topItems.Count(), nextCellTopN));
                return topItems.Skip(r).First().CellID;
            }
            else
            {
                return otherCells.Skip(Random.Shared.Next(otherCells.Count())).First().ID;

            }

        }
    }
}
