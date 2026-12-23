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

namespace Lucene.Index;
/// <summary>
/// How a partitioned merge splits its inputs: for every input segment, the doc range each output
/// takes from it. Returned by {@link MergePolicy.OneMerge#getDocRangePartitions(List)}.
/// </summary>
/// <remarks>@lucene.experimental</remarks>
public sealed class DocRangePartitions
{
    private readonly int[][] boundaries;

    /// <summary>
    /// Builds a partitioning from one boundary array per input segment, in the order of {@link
    /// MergePolicy.OneMerge#segments}. Each array holds {@code outputCount + 1} non-decreasing doc ids
    /// starting at {@code 0}, so output {@code o} takes docs {@code [b[o], b[o + 1])}; every array
    /// must have the same length, and the last entry must be that input's {@code maxDoc}, which {@link
    /// IndexWriter} checks against the readers.
    /// </summary>
    public static DocRangePartitions Of(int[][] boundariesPerInput)
    {
        if (boundariesPerInput.Length == 0)
        {
            throw new ArgumentException("a partitioning must cover at least one input segment");
        }

        int length = boundariesPerInput[0].Length;
        if (length < 2)
        {
            throw new ArgumentException("a partitioning must have at least one output, got boundaries of length " + length);
        }

        int[][] copy = new int[boundariesPerInput.Length][];
        for (int input = 0; input < boundariesPerInput.Length; input++)
        {
            int[] b = (int[])boundariesPerInput[input].Clone();
            if (b.Length != length)
            {
                throw new ArgumentException("input " + input + " has " + (b.Length - 1) + " outputs but input 0 has " + (length - 1) + "; every input is split into the same number of outputs");
            }

            if (b[0] != 0)
            {
                throw new ArgumentException("input " + input + " must start at doc 0, got " + b[0]);
            }

            for (int output = 1; output < b.Length; output++)
            {
                if (b[output] < b[output - 1])
                {
                    throw new ArgumentException("input " + input + " has boundaries that go backwards at output " + output);
                }
            }

            copy[input] = b;
        }

        return new DocRangePartitions(copy);
    }

    private DocRangePartitions(int[][] boundaries)
    {
        this.boundaries = boundaries;
    }

    /// <summary>
    /// Number of input segments, matching {@link MergePolicy.OneMerge#segments}.
    /// </summary>
    public int InputCount()
    {
        return boundaries.Length;
    }

    /// <summary>
    /// Number of output segments the merge writes.
    /// </summary>
    public int OutputCount()
    {
        return boundaries[0].Length - 1;
    }

    /// <summary>
    /// First doc of {@code input} that {@code output} takes.
    /// </summary>
    public int Start(int input, int output)
    {
        return boundaries[input][output];
    }

    /// <summary>
    /// Doc after the last one of {@code input} that {@code output} takes.
    /// </summary>
    public int End(int input, int output)
    {
        return boundaries[input][output + 1];
    }

    /// <summary>
    /// The boundaries of {@code input}, as {@link #of} takes them. Returns a copy, so a policy
    /// deriving a partitioning from another one can adjust them in place.
    /// </summary>
    public int[] Boundaries(int input)
    {
        return (int[])boundaries[input].Clone();
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("DocRangePartitions(outputs=").Append(OutputCount());
        for (int input = 0; input < boundaries.Length; input++)
        {
            sb.Append(input == 0 ? ", " : " ").Append(DummyArrays.ToString(boundaries[input]));
        }

        return sb.Append(')').ToString();
    }
}
