using System;
using System.Collections.Generic;
using System.Text;

namespace NuralGridTest.Core
{
    public static class CellGrowthDataHelper
    {
        extension(IEnumerable<CellGrowthData> datas)
        {
            public IEnumerable<CellGrowthData> RMSNorm(bool reverse=false)
            {
                var max=datas.MaxBy(x => x.Weight).Weight;
                var min=datas.MinBy(x => x.Weight).Weight;
                if (max == min)
                {
                    return from item in datas
                           select new CellGrowthData(item.CellID, 0.5f);
                }
                if (reverse)
                {
                    return from item in datas
                           select new CellGrowthData(item.CellID, 1-(item.Weight - min) / (max - min));
                }
                else
                {
                    return from item in datas
                           select new CellGrowthData(item.CellID, (item.Weight - min) / (max - min));
                }
                
            }

            

            public IEnumerable<CellGrowthData> DivideWeight(float divisor)
            {
                return from item in datas
                       select new CellGrowthData(item.CellID, item.Weight / divisor);
            }

            public IEnumerable<CellGrowthData> MultiplyWeight(float multiplier)
            {
                return from item in datas
                       select new CellGrowthData(item.CellID, item.Weight * multiplier);
            }
        }
    }
}
