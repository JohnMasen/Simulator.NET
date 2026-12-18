using System.Drawing;

namespace NuralGridTest.Core
{
    public class Cell
    {
        public required int ID { get; init; }
        public required WeightsGrid Weights { get;init; }
        public required Point Position { get; init; }
        public required ICellActivate Activator { get; init; }
        /// <summary>
        /// Gets or sets the energy available for growth.
        /// </summary>
        public int GrowthEnergy { get; set; }

        /// <summary>
        /// Inputs from other cells, represented by their IDs. This list is used to determine which cells are providing input to this cell.
        /// </summary>
        public List<int> Inputs { get; } = new List<int>();
        public List<float> InputWeights { get; } = new List<float>();

        public float Output { get; private set; }
        public float Value { get; set; }
        public float NextValue { get; set; }
        private float lastValue;
        
        public void Step(IEnumerable<Cell> cells)
        {
            var inputWeights = Inputs.Zip(InputWeights);

            var valueSumList = from c in cells
                           join w in inputWeights on c.ID equals w.First
                               select c.Value*w.Second;
            float inputSum = valueSumList.Sum();
            NextValue= Activator.Activate(inputSum, lastValue);
        }

        public void CommitStep()
        {
            lastValue = Value;
            Value = NextValue;
        }

    }
}
