using System.Text;

namespace Lucene.Index;

/// <summary>
/// How a partitioned merge splits its inputs: for every input segment, the doc range each output
/// takes from it. Returned by <see cref="Lucene.Index.MergePolicy.OneMerge.GetDocRangePartitions(IList{CodecReader})"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class DocRangePartitions
{
    private readonly int[][] boundaries;

    /// <summary>
    /// Builds a partitioning from one boundary array per input segment, in the order of <c>MergePolicy.OneMerge.Segments</c>. Each array holds <c>outputCount + 1</c> non-decreasing doc ids
    /// starting at <c>0</c>, so output <c>o</c> takes docs <c>[b[o], b[o + 1])</c>; every array
    /// must have the same length, and the last entry must be that input's <c>maxDoc</c>, which <see cref="IndexWriter"/> checks against the readers.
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
    /// Number of input segments, matching <c>MergePolicy.OneMerge.Segments</c>.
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
    /// First doc of <c>input</c> that <c>output</c> takes.
    /// </summary>
    public int Start(int input, int output)
    {
        return boundaries[input][output];
    }

    /// <summary>
    /// Doc after the last one of <c>input</c> that <c>output</c> takes.
    /// </summary>
    public int End(int input, int output)
    {
        return boundaries[input][output + 1];
    }

    /// <summary>
    /// The boundaries of <c>input</c>, as <see cref="Of"/> takes them. Returns a copy, so a policy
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
            sb.Append(input == 0 ? ", " : " ").Append(Arrays.ToString(boundaries[input]));
        }

        return sb.Append(')').ToString();
    }
}
