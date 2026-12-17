using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace NuralGridTest.Core
{
    /// <summary>
    /// Represents a set of weights organized into a fixed number of columns.
    /// </summary>
    /// <param name="weights">The memory containing the grid weights.</param>
    /// <param name="columns">The number of columns in the weight grid.</param>
    public class WeightsGrid
    {
        public ReadOnlyMemory<float> Weights { get; init; }
        public int Rows { get; init; }
        public int Columns { get; init; }
        public int CurrentIndex { get; private set; }
        public WeightsGrid(ReadOnlyMemory<float> weights, int columns)
        {
            if (weights.IsEmpty)
            {
                throw new ArgumentException("weights cannot be empty.", nameof(weights));
            }
            if (columns<=0)
            {
                throw new ArgumentOutOfRangeException(nameof(columns), $"columns must bigger than zero, current value ={columns}");
            }
            if ((weights.Length % columns) !=0)
            {
                throw new ArgumentException("The length of the weights must be a multiple of the number of columns.", nameof(weights));
            }

            Rows = weights.Length / columns;
            Weights = weights;
            Columns = columns;
            CurrentIndex = 0;
        }

        /// <summary>
        /// Get the next weight, each time it picks a random value in current column and advance current index to next column
        /// </summary>
        /// <returns>The selected weight value</returns>
        /// <remarks>
        /// Current column is selected by <see cref="CurrentIndex"/>, and the weight is randomly selected from that column. After retrieving the weight, CurrentIndex is incremented to point to the next column. If CurrentIndex exceeds the number of columns, it wraps around to 0.
        /// </remarks>
        public float GetWeight()
        {
            int index = Random.Shared.Next(Rows) * Columns + CurrentIndex++;
            CurrentIndex = CurrentIndex % Columns;
            return Weights.Span[index];
        }

    }
}
