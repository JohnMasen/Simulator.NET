using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace NuralGridTest.Core.CellGrowthRules
{
    /// <summary>
    /// Assigns each candidate a random score in [0, 1) for weighted target selection.
    /// </summary>
    public class ScoreByRandom : ICellGrowthRule
    {
        public IEnumerable<CellGrowthData> Execute(Cell currentCell, IEnumerable<Cell> candidats)
        {
            return from item in candidats
                   select new CellGrowthData(item.ID, Random.Shared.NextSingle());
        }
    }
}
