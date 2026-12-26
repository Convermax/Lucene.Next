using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
using static Lucene.Util.Fst.FST;
using ByteSequencesWriter = Lucene.Util.OfflineSorter.ByteSequencesWriter;
using BytesReader = Lucene.Util.Fst.FST.BytesReader;

namespace Lucene.Search.Suggest.Fst;

/// <summary>
/// <para>
/// Suggester based on a weighted FST: it first traverses the prefix, then walks the <i>n</i>
/// shortest paths to retrieve top-ranked suggestions.
/// </para>
/// <para>
/// <b>NOTE</b>: Input weights must be between 0 and <see cref="int.MaxValue"/>, any other values
/// will be rejected.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class WFSTCompletionLookup : Lookup
{
    /// <summary>
    /// FST&lt;Long&gt;, weights are encoded as costs: (Integer.MAX_VALUE-weight)
    /// </summary>
    // NOTE: like FSTSuggester, this is really a WFSA, if you want to
    // customize the code to add some output you should use PairOutputs.
    private FST<Long> fst = null;

    /// <summary>
    /// True if exact match suggestions should always be returned first.
    /// </summary>
    private readonly bool exactFirst;

    /// <summary>
    /// Number of entries the lookup was built with
    /// </summary>
    private long count = 0;

    private readonly Directory tempDir;
    private readonly string tempFileNamePrefix;

    /// <summary>
    /// Calls <see cref="WFSTCompletionLookup(Directory, string, bool)">WFSTCompletionLookup(null,null,true)</see>
    /// </summary>
    public WFSTCompletionLookup(Directory tempDir, string tempFileNamePrefix) : this(tempDir, tempFileNamePrefix, true)
    {
    }

    /// <summary>
    /// Creates a new suggester.
    /// </summary>
    /// <param name="exactFirst"><c>true</c> if suggestions that match the prefix exactly should always
    ///     be returned first, regardless of score. This has no performance impact, but could result in
    ///     low-quality suggestions.</param>
    public WFSTCompletionLookup(Directory tempDir, string tempFileNamePrefix, bool exactFirst)
    {
        this.exactFirst = exactFirst;
        this.tempDir = tempDir;
        this.tempFileNamePrefix = tempFileNamePrefix;
    }

    public override void Build(IInputIterator iterator)
    {
        if (iterator.HasPayloads())
        {
            throw new ArgumentException("this suggester doesn't support payloads");
        }

        if (iterator.HasContexts())
        {
            throw new ArgumentException("this suggester doesn't support contexts");
        }

        long newCount = 0;
        BytesRef scratch = new BytesRef();
        IInputIterator iter = new WFSTInputIterator(tempDir, tempFileNamePrefix, iterator);
        IntsRefBuilder scratchInts = new IntsRefBuilder();
        BytesRefBuilder previous = null;
        PositiveIntOutputs outputs = PositiveIntOutputs.Singleton;
        FSTCompiler<Long> fstCompiler = new FSTCompiler.Builder<Long>(Lucene.Util.Fst.FST.InputType.Byte1, outputs).Build();
        while ((scratch = iter.Next()) != null)
        {
            long cost = iter.Weight();

            if (previous == null)
            {
                previous = new BytesRefBuilder();
            }
            else if (scratch.Equals(previous.Get()))
            {
                continue; // for duplicate suggestions, the best weight is actually
                // added
            }

            Lucene.Util.Fst.Util.ToIntsRef(scratch, scratchInts);
            fstCompiler.Add(scratchInts.Get(), cost);
            previous.CopyBytes(scratch);
            newCount++;
        }

        fst = Lucene.Util.Fst.FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.FSTReader);
        Volatile.Write(ref count, newCount);
    }

    public override bool Store(DataOutput output)
    {
        output.WriteVLong(Volatile.Read(ref count));
        if (fst == null)
        {
            return false;
        }

        fst.Save(output, output);
        return true;
    }

    public override bool Load(DataInput input)
    {
        Volatile.Write(ref count, input.ReadVLong());
        this.fst = new FST<Long>(ReadMetadata(input, PositiveIntOutputs.Singleton), input);
        return true;
    }

    public override IList<LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, bool onlyMorePopular, int num)
    {
        if (contexts != null)
        {
            throw new ArgumentException("this suggester doesn't support contexts");
        }

        if (Asserts.Enabled && !(num > 0))
            throw new InvalidOperationException("num>0");

        if (onlyMorePopular)
        {
            throw new ArgumentException("this suggester only works with onlyMorePopular=false");
        }

        if (fst == null)
        {
            return Collections.EmptyList<LookupResult>();
        }

        BytesRefBuilder scratch = new BytesRefBuilder();
        scratch.CopyChars(key);
        int prefixLength = scratch.Length;
        Arc<Long> arc = new Arc<Long>();

        // match the prefix portion exactly
        Long prefixOutput = null;
        try
        {
            prefixOutput = LookupPrefix(scratch.Get(), arc);
        }
        catch (IOException bogus)
        {
            throw new Exception(bogus.Message, bogus);
        }

        if (prefixOutput == null)
        {
            return Collections.EmptyList<LookupResult>();
        }

        IList<LookupResult> results = new List<LookupResult>(num);
        CharsRefBuilder spare = new CharsRefBuilder();
        if (exactFirst && arc.IsFinal)
        {
            spare.CopyUTF8Bytes(scratch.Get());
            results.Add(new LookupResult(spare.ToString(), DecodeWeight(prefixOutput.LongValue + arc.NextFinalOutput.LongValue)));
            if (--num == 0)
            {
                return results; // that was quick
            }
        }

        // complete top-N
        Lucene.Util.Fst.Util.TopResults<Long> completions = null;
        try
        {
            completions = Lucene.Util.Fst.Util.ShortestPaths(fst, arc, prefixOutput, Comparator.NaturalOrder<Long>(), num, !exactFirst);
            if (Asserts.Enabled && !completions.IsComplete)
                throw new InvalidOperationException("completions.IsComplete");
        }
        catch (IOException bogus)
        {
            throw new Exception(bogus.Message, bogus);
        }

        BytesRefBuilder suffix = new BytesRefBuilder();
        foreach (Lucene.Util.Fst.Util.Result<Long> completion in completions)
        {
            scratch.Length = prefixLength;
            // append suffix
            Lucene.Util.Fst.Util.ToBytesRef(completion.Input, suffix);
            scratch.Append(suffix);
            spare.CopyUTF8Bytes(scratch.Get());
            results.Add(new LookupResult(spare.ToString(), DecodeWeight(completion.Output)));
        }

        return results;
    }

    private Long LookupPrefix(BytesRef scratch, Arc<Long> arc)
    {
        if (Asserts.Enabled && !(0 == fst.Outputs.NoOutput.LongValue))
            throw new InvalidOperationException("0==fst.Outputs.NoOutput.LongValue");
        long output = 0;
        BytesReader bytesReader = fst.GetBytesReader();

        fst.GetFirstArc(arc);

        byte[] bytes = scratch.Bytes;
        int pos = scratch.Offset;
        int end = pos + scratch.Length;
        while (pos < end)
        {
            if (fst.FindTargetArc(bytes[pos++] & 0xff, arc, arc, bytesReader) == null)
            {
                return null;
            }
            else
            {
                output += arc.Output.LongValue;
            }
        }

        return (Long)output;
    }

    /// <summary>
    /// Returns the weight associated with an input string, or null if it does not exist.
    /// </summary>
    public virtual object Get(string key)
    {
        if (fst == null)
        {
            return null;
        }

        Arc<Long> arc = new Arc<Long>();
        Long result = null;
        try
        {
            result = LookupPrefix(new BytesRef(key), arc);
        }
        catch (IOException bogus)
        {
            throw new Exception(bogus.Message, bogus);
        }

        if (result == null || !arc.IsFinal)
        {
            return null;
        }
        else
        {
            return DecodeWeight(result.LongValue + arc.NextFinalOutput.LongValue);
        }
    }

    /// <summary>
    /// cost -&gt; weight
    /// </summary>
    private static int DecodeWeight(long encoded)
    {
        return (int)(int.MaxValue - encoded);
    }

    /// <summary>
    /// weight -&gt; cost
    /// </summary>
    private static int EncodeWeight(long value)
    {
        if (value < 0 || value > int.MaxValue)
        {
            throw new NotSupportedException("cannot encode value: " + value);
        }

        return int.MaxValue - (int)value;
    }

    private sealed class WFSTInputIterator : SortedInputIterator
    {
        internal WFSTInputIterator(Directory tempDir, string tempFileNamePrefix, IInputIterator source) : base(tempDir, tempFileNamePrefix, source)
        {
            if (Asserts.Enabled && !(source.HasPayloads() == false))
                throw new InvalidOperationException("source.HasPayloads()==false");
        }

        protected override void Encode(ByteSequencesWriter writer, ByteArrayDataOutput output, byte[] buffer, BytesRef spare, BytesRef payload, HashSet<BytesRef> contexts, long weight)
        {
            if (spare.Length + 4 >= buffer.Length)
            {
                buffer = ArrayUtil.Grow(buffer, spare.Length + 4);
            }

            output.Reset(buffer);
            output.WriteBytes(spare.Bytes, spare.Offset, spare.Length);
            output.WriteInt(EncodeWeight(weight));
            writer.Write(buffer, 0, output.Position);
        }

        protected override long Decode(BytesRef scratch, ByteArrayDataInput tmpInput)
        {
            scratch.Length -= 4; // int
            // skip suggestion:
            tmpInput.Reset(scratch.Bytes, scratch.Offset + scratch.Length, 4);
            return tmpInput.ReadInt();
        }
    }

    /// <summary>
    /// Returns byte size of the underlying FST.
    /// </summary>
    public override long RamBytesUsed => (fst == null) ? 0 : fst.RamBytesUsed;

    public override ICollection<IAccountable> GetChildResources()
    {
        if (fst == null)
        {
            return Collections.EmptyList<IAccountable>();
        }
        else
        {
            return Collections.Singleton(Accountables.NamedAccountable("fst", fst));
        }
    }

    public override long Count => Volatile.Read(ref count);
}
