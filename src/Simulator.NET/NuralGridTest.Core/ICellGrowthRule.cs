using System;
using System.Collections.Generic;
using System.Text;

namespace NuralGridTest.Core
{
    
    public interface ICellGrowthRule
    {
        IEnumerable<CellGrowthData> Execute(Cell currentCell, IEnumerable<Cell> candidats);
    }
}
