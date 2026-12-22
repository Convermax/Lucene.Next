using static Lucene.Index.PointValues;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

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