using J2N;

namespace Lucene.Tests.Index;

public class PointsStackTracker
{
    private readonly int numDims;
    private readonly int bytesPerDim;
    public readonly IList<Cell> stack = new List<Cell>();
    /// <summary>
    /// Individual BKD stack frame
    /// </summary>
    public class Cell
    {
        public readonly byte[] minPackedValue;
        public readonly byte[] maxPackedValue;
        public Cell(PointsStackTracker pclass, byte[] minPackedValue, byte[] maxPackedValue)
        {
            this.pclass = pclass;
            this.minPackedValue = (byte[])minPackedValue.Clone();
            this.maxPackedValue = (byte[])maxPackedValue.Clone();
        }

        public virtual bool Contains(Cell other)
        {
            for (int dim = 0; dim < this.pclass.numDims; dim++)
            {
                int offset = dim * this.pclass.bytesPerDim;
                // other.min < min?
                if (DummyArrays.CompareUnsigned(other.minPackedValue, offset, offset + this.pclass.bytesPerDim, minPackedValue, offset, offset + this.pclass.bytesPerDim) < 0)
                {
                    return false;
                }

                // other.max > max?
                if (DummyArrays.CompareUnsigned(other.maxPackedValue, offset, offset + this.pclass.bytesPerDim, maxPackedValue, offset, offset + this.pclass.bytesPerDim) > 0)
                {
                    return false;
                }
            }

            return true;
        }

        private readonly PointsStackTracker pclass;
    }

    public PointsStackTracker(int numDims, int bytesPerDim)
    {
        this.numDims = numDims;
        this.bytesPerDim = bytesPerDim;
    }

    public virtual void OnCompare(byte[] minPackedValue, byte[] maxPackedValue)
    {
        Cell cell = new Cell(this, minPackedValue, maxPackedValue);
        // Pop stack:
        while (stack.Count > 0 && stack[stack.Count - 1].Contains(cell) == false)
        {
            stack.RemoveAt(stack.Count - 1); // System.out.println("  pop");
        }

        // Push stack:
        stack.Add(cell);
    } // TODO: expose other details about the stack...
}
