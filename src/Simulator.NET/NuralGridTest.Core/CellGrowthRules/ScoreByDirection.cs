using System;
using System.Collections.Generic;
using System.Text;

namespace NuralGridTest.Core.CellGrowthRules
{
    /// <summary>
    /// Scores candidate directions from 0 to 1; higher scores are preferred.
    /// </summary>
    /// <remarks>
    /// Each axis contributes according to its direction only, independent of displacement magnitude.
    /// Zero bias or displacement is neutral (0).
    /// </remarks>
    public class ScoreByDirection : ICellGrowthRule
    {
        private readonly float xBias;
        private readonly float yBias;

        /// <param name="xBias">Bias from -1 to 1; positive values favor increasing X.</param>
        /// <param name="yBias">Bias from -1 to 1; positive values favor increasing Y.</param>
        /// <exception cref="ArgumentOutOfRangeException">A bias is not finite or is outside [-1, 1].</exception>
        public ScoreByDirection(float xBias, float yBias)
        {
            if (!float.IsFinite(xBias) || xBias < -1 || xBias > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(xBias), "Bias must be finite and between -1 and 1.");
            }
            if (!float.IsFinite(yBias) || yBias < -1 || yBias > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(yBias), "Bias must be finite and between -1 and 1.");
            }

            this.xBias = xBias;
            this.yBias = yBias;
        }

        public IEnumerable<CellGrowthData> Execute(Cell currentCell, IEnumerable<Cell> candidates)
        {
            ArgumentNullException.ThrowIfNull(currentCell);
            ArgumentNullException.ThrowIfNull(candidates);

            return candidates.Select(item =>
            {
                int xDirection = item.Position.X.CompareTo(currentCell.Position.X); //is target at right side of current cell
                int yDirection = item.Position.Y.CompareTo(currentCell.Position.Y);// is target at top of current cell

                int preferredX = Random.Shared.NextSingle() < (xBias + 1f) / 2f ? 1 : -1; //shall we use right side
                int preferredY = Random.Shared.NextSingle() < (yBias + 1f) / 2f ? 1 : -1;//shall we use top side

                float score = 0;
                if (preferredX == xDirection)
                {
                    score += 0.5f;
                }
                if (preferredY == yDirection)
                {
                    score += 0.5f;
                }
                return new CellGrowthData(item.ID, score);
            });
        }
    }
}
