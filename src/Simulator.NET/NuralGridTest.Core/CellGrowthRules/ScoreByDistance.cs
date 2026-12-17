using System;
using System.Collections.Generic;
using System.Text;

namespace NuralGridTest.Core.CellGrowthRules
{
    internal class ScoreByDistance : ICellGrowthRule
    {

        public IEnumerable<CellGrowthData> Execute(Cell currentCell, IEnumerable<Cell> candidats)
        {
            var items= from item in candidats
                   select new CellGrowthData(item.ID,Math.Abs(item.Position.X-currentCell.Position.X)+Math.Abs(item.Position.Y-currentCell.Position.Y));
            return items.RMSNorm().ReverseBias();
        }
    }
}
