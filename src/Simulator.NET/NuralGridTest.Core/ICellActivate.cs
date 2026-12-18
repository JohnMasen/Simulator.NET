using System;
using System.Collections.Generic;
using System.Text;

namespace NuralGridTest.Core
{
    public interface ICellActivate
    {
        float Activate(float input, float lastValue);
    }
}
