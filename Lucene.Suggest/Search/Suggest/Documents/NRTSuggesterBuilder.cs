using Lucene.Analysis.Miscellaneous;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
using static Lucene.Search.Suggest.Documents.NRTSuggester;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// Builder for <see cref="NRTSuggester"/>
/// </summary>
internal sealed class NRTSuggesterBuilder
{
    /// <summary>
    /// Label used to separate surface form and docID in the output
    /// </summary>
    public static readonly int PayloadSep = ConcatenateGraphFilter.SepLabel;

    /// <summary>
    /// Marks end of the analyzed input and start of dedup byte.
    /// </summary>
    public static readonly int EndByte = 0x0;

    private readonly PairOutputs<Long, BytesRef> outputs;
    private readonly FSTCompiler<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fstCompiler;
    private readonly IntsRefBuilder scratchInts = new IntsRefBuilder();
    private readonly BytesRefBuilder analyzed = new BytesRefBuilder();
    private readonly List<Entry> entries;
    private readonly int payloadSep;
    private readonly int endByte;

    private int maxAnalyzedPathsPerOutput = 0;

    /// <summary>
    /// Create a builder for <see cref="NRTSuggester"/>
    /// </summary>
    public NRTSuggesterBuilder()
    {
        this.payloadSep = PayloadSep;
        this.endByte = EndByte;
        this.outputs = new PairOutputs<Long, BytesRef>(PositiveIntOutputs.Singleton, ByteSequenceOutputs.Singleton);
        this.entries = new List<Entry>();
        this.fstCompiler = new FSTCompiler.Builder<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>(FST.InputType.Byte1, outputs).Build();
    }

    /// <summary>
    /// Initializes an FST input term to add entries against
    /// </summary>
    public void StartTerm(BytesRef analyzed)
    {
        this.analyzed.CopyBytes(analyzed);
        this.analyzed.Append((byte)endByte);
    }

    /// <summary>
    /// Adds an entry for the latest input term, should be called after <see cref="StartTerm(Lucene.Util.BytesRef)"/> on the desired input
    /// </summary>
    public void AddEntry(int docID, BytesRef surfaceForm, long weight)
    {
        BytesRef payloadRef = NRTSuggester.PayLoadProcessor.Make(surfaceForm, docID, payloadSep);
        Entry entry = new Entry(payloadRef, Encode(weight));
        // Match OpenJDK PriorityQueue heap-array order for identical FST output on iteration.
        int k = entries.Count;
        entries.Add(entry);
        while (k > 0)
        {
            int parent = (k - 1) >>> 1;
            Entry e = entries[parent];
            if (entry.CompareTo(e) >= 0)
            {
                break;
            }

            entries[k] = e;
            k = parent;
        }

        entries[k] = entry;
    }

    /// <summary>
    /// Writes all the entries for the FST input term
    /// </summary>
    public void FinishTerm()
    {
        int numArcs = 0;
        int numDedupBytes = 1;
        analyzed.Grow(analyzed.Length + 1);
        analyzed.Length = analyzed.Length + 1;
        foreach (Entry entry in entries)
        {
            if (numArcs == MaxNumArcsForDedupByte(numDedupBytes))
            {
                analyzed.SetByteAt(analyzed.Length - 1, (byte)(numArcs));
                analyzed.Grow(analyzed.Length + 1);
                analyzed.Length = analyzed.Length + 1;
                numArcs = 0;
                numDedupBytes++;
            }

            analyzed.SetByteAt(analyzed.Length - 1, (byte)numArcs++);
            Lucene.Util.Fst.Util.ToIntsRef(analyzed.Get(), scratchInts);
            fstCompiler.Add(scratchInts.Get(), outputs.NewPair(entry.Weight, entry.Payload));
        }

        maxAnalyzedPathsPerOutput = Math.Max(maxAnalyzedPathsPerOutput, entries.Count);
        entries.Clear();
    }

    /// <summary>
    /// Builds and stores a FST that can be loaded with <see cref="NRTSuggester.Load(IndexInput)"/>)}
    /// </summary>
    public bool Store(DataOutput output)
    {
        FST<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fst = Lucene.Util.Fst.FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.FSTReader);
        if (fst == null)
        {
            return false;
        }

        fst.Save(output, output);

        /* write some more  meta-info */
        if (Asserts.Enabled && !(maxAnalyzedPathsPerOutput > 0))
            throw new InvalidOperationException("maxAnalyzedPathsPerOutput>0");
        output.WriteVInt(maxAnalyzedPathsPerOutput);
        output.WriteVInt(EndByte);
        output.WriteVInt(PayloadSep);
        return true;
    }

    /// <summary>
    /// <para>
    /// Num arcs for nth dedup byte: if n &lt;= 5: 1 + (2 * n) else: (1 + (2 * n)) * n
    /// </para>
    /// <para>
    /// TODO: is there a better way to make the fst built to be more TopNSearcher friendly?
    /// </para>
    /// </summary>
    private static int MaxNumArcsForDedupByte(int currentNumDedupBytes)
    {
        long maxArcs = 2 * (long)currentNumDedupBytes + 1;
        // return immediately when maxArcs is greater than 255 to prevent integer overflow
        if (maxArcs >= 255)
        {
            return 255;
        }

        if (currentNumDedupBytes > 5)
        {
            maxArcs *= currentNumDedupBytes;
        }

        return (int)Math.Min(maxArcs, 255);
    }

    private record Entry(BytesRef Payload, long Weight) : IComparable<Entry>
    {
        public virtual int CompareTo(Entry o)
        {
            return Weight.CompareTo(o.Weight);
        }
    }
}
