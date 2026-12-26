using System.Buffers.Binary;
using Lucene.Codecs;
using Lucene.Search.Suggest.Tst;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
using static Lucene.Util.Fst.FST;
using Completion = Lucene.Search.Suggest.Fst.FSTCompletion.Completion;

namespace Lucene.Search.Suggest.Fst;

/// <summary>
/// <para>
/// An adapter from <see cref="Lookup"/> API to <see cref="FSTCompletion"/>.
/// </para>
/// <para>
/// This adapter differs from <see cref="FSTCompletion"/> in that it attempts to discretize any
/// "weights" as passed from in <see cref="IInputIterator.Weight()"/> to match the number of buckets. For
/// the rationale for bucketing, see <see cref="FSTCompletion"/>.
/// </para>
/// <para>
/// <b>Note:</b>Discretization requires an additional sorting pass.
/// </para>
/// <para>
/// The range of weights for bucketing/ discretization is determined by sorting the input by
/// weight and then dividing into equal ranges. Then, scores within each range are assigned to that
/// bucket.
/// </para>
/// <para>
/// Note that this means that even large differences in weights may be lost during automaton
/// construction, but the overall distinction between "classes" of weights will be preserved
/// regardless of the distribution of weights.
/// </para>
/// <para>
/// For fine-grained control over which weights are assigned to which buckets, use <see cref="FSTCompletion"/> directly or <see cref="TSTLookup"/>, for example.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="FSTCompletion"/>
public class FSTCompletionLookup : Lookup
{
    /// <summary>
    /// An invalid bucket count if we're creating an object of this class from an existing FST.
    /// </summary>
    /// <seealso cref="FSTCompletionLookup(Directory, string, FSTCompletion, bool)"/>
    private static readonly int InvalidBucketsCount = -1;

    /// <summary>
    /// <para>
    /// Shared tail length for conflating in the created automaton. Setting this to larger values
    /// (<see cref="int.MaxValue"/>) will create smaller (or minimal) automata at the cost of RAM for
    /// keeping nodes hash in the <see cref="FST"/>.
    /// </para>
    /// <para>
    /// Empirical pick.
    /// </para>
    /// </summary>
    private static readonly int sharedTailLength = 5;

    private readonly Directory tempDir;
    private readonly string tempFileNamePrefix;

    private int buckets;
    private bool exactMatchFirst;

    /// <summary>
    /// Automaton used for completions with higher weights reordering.
    /// </summary>
    private FSTCompletion higherWeightsCompletion;

    /// <summary>
    /// Automaton used for normal completions.
    /// </summary>
    private FSTCompletion normalCompletion;

    /// <summary>
    /// Number of entries the lookup was built with
    /// </summary>
    private long count = 0;

    /// <summary>
    /// This constructor should only be used to read a previously saved suggester.
    /// </summary>
    public FSTCompletionLookup() : this(null, null)
    {
    }

    /// <summary>
    /// This constructor prepares for creating a suggested FST using the <see cref="Build(IInputIterator)"/>
    /// method. The number of weight discretization buckets is set to <see cref="FSTCompletion.DefaultBuckets"/> and exact matches are promoted to the top of the suggestions
    /// list.
    /// </summary>
    public FSTCompletionLookup(Directory tempDir, string tempFileNamePrefix) : this(tempDir, tempFileNamePrefix, FSTCompletion.DefaultBuckets, true)
    {
    }

    /// <summary>
    /// This constructor prepares for creating a suggested FST using the <see cref="Build(IInputIterator)"/>
    /// method.
    /// </summary>
    /// <param name="buckets">The number of weight discretization buckets (see <see cref="FSTCompletion"/> for
    ///     details).</param>
    /// <param name="exactMatchFirst">If <c>true</c> exact matches are promoted to the top of the
    ///     suggestions list. Otherwise they appear in the order of discretized weight and alphabetical
    ///     within the bucket.</param>
    public FSTCompletionLookup(Directory tempDir, string tempFileNamePrefix, int buckets, bool exactMatchFirst)
    {
        this.buckets = buckets;
        this.exactMatchFirst = exactMatchFirst;
        this.tempDir = tempDir;
        this.tempFileNamePrefix = tempFileNamePrefix;
    }

    /// <summary>
    /// This constructor takes a pre-built automaton.
    /// </summary>
    /// <param name="completion">An instance of <see cref="FSTCompletion"/>.</param>
    /// <param name="exactMatchFirst">If <c>true</c> exact matches are promoted to the top of the
    ///     suggestions list. Otherwise they appear in the order of discretized weight and alphabetical
    ///     within the bucket.</param>
    public FSTCompletionLookup(Directory tempDir, string tempFileNamePrefix, FSTCompletion completion, bool exactMatchFirst) : this(tempDir, tempFileNamePrefix, InvalidBucketsCount, exactMatchFirst)
    {
        this.normalCompletion = new FSTCompletion(completion.FST, false, exactMatchFirst);
        this.higherWeightsCompletion = new FSTCompletion(completion.FST, true, exactMatchFirst);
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

        OfflineSorter sorter = new OfflineSorter(tempDir, tempFileNamePrefix);
        ExternalRefSorter externalSorter = new ExternalRefSorter(sorter);
        IndexOutput tempInput = tempDir.CreateTempOutput(tempFileNamePrefix, "input", IOContext.Default);
        string tempSortedFileName = null;

        OfflineSorter.ByteSequencesWriter writer = new OfflineSorter.ByteSequencesWriter(tempInput);
        OfflineSorter.ByteSequencesReader reader = null;

        // Push floats up front before sequences to sort them. For now, assume they are non-negative.
        // If negative floats are allowed some trickery needs to be done to find their byte order.
        try
        {
            byte[] buffer = new byte[0];
            ByteArrayDataOutput output = new ByteArrayDataOutput(buffer);
            BytesRef spare;
            int inputLineCount = 0;
            while ((spare = iterator.Next()) != null)
            {
                if (spare.Length + 4 >= buffer.Length)
                {
                    buffer = ArrayUtil.GrowNoCopy(buffer, spare.Length + 4);
                }

                output.Reset(buffer);
                int encodedWeight = EncodeWeight(iterator.Weight());
                // write bytes for comparing in lexicographically order
                output.WriteInt(BinaryPrimitives.ReverseEndianness(encodedWeight));
                output.WriteBytes(spare.Bytes, spare.Offset, spare.Length);
                writer.Write(buffer, 0, output.Position);
                inputLineCount++;
            }

            CodecUtil.WriteFooter(tempInput);
            writer.Dispose();

            // We don't know the distribution of scores and we need to bucket them, so we'll sort
            // and divide into equal buckets.
            tempSortedFileName = sorter.Sort(tempInput.Name);
            tempDir.DeleteFile(tempInput.Name);

            FSTCompletionBuilder builder = new FSTCompletionBuilder(buckets, externalSorter, sharedTailLength);

            reader = new OfflineSorter.ByteSequencesReader(tempDir.OpenChecksumInput(tempSortedFileName), tempSortedFileName);
            long line = 0;
            int previousBucket = 0;
            int previousScore = 0;
            ByteArrayDataInput input = new ByteArrayDataInput();
            BytesRef tmp2 = new BytesRef();
            long newCount = 0;
            while (true)
            {
                BytesRef scratch = reader.Next();
                if (scratch == null)
                {
                    break;
                }

                input.Reset(scratch.Bytes, scratch.Offset, scratch.Length);
                int currentScore = input.ReadInt();

                int bucket;
                if (line > 0 && currentScore == previousScore)
                {
                    bucket = previousBucket;
                }
                else
                {
                    bucket = (int)(line * buckets / inputLineCount);
                }

                previousScore = currentScore;
                previousBucket = bucket;

                // Only append the input, discard the weight.
                tmp2.Bytes = scratch.Bytes;
                tmp2.Offset = scratch.Offset + input.Position;
                tmp2.Length = scratch.Length - input.Position;
                builder.Add(tmp2, bucket);

                line++;
                newCount++;
            }

            // The two FSTCompletions share the same automaton.
            this.higherWeightsCompletion = builder.Build();
            this.normalCompletion = new FSTCompletion(higherWeightsCompletion.FST, false, exactMatchFirst);
            Volatile.Write(ref this.count, newCount);
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(reader, writer, externalSorter);
            IOUtils.DeleteFilesIgnoringExceptions(tempDir, tempInput.Name, tempSortedFileName);
        }
    }

    /// <summary>
    /// weight -&gt; cost
    /// </summary>
    private static int EncodeWeight(long value)
    {
        if (value < int.MinValue || value > int.MaxValue)
        {
            throw new NotSupportedException("cannot encode value: " + value);
        }

        return (int)value;
    }

    public override IList<LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, bool higherWeightsFirst, int num)
    {
        if (contexts != null)
        {
            throw new ArgumentException("this suggester doesn't support contexts");
        }

        IList<Completion> completions;
        if (higherWeightsFirst)
        {
            completions = higherWeightsCompletion.Lookup(key, num);
        }
        else
        {
            completions = normalCompletion.Lookup(key, num);
        }

        List<LookupResult> results = new List<LookupResult>(completions.Count);
        CharsRefBuilder spare = new CharsRefBuilder();
        foreach (Completion c in completions)
        {
            spare.CopyUTF8Bytes(c.Utf8);
            results.Add(new LookupResult(spare.ToString(), c.Bucket));
        }

        return results;
    }

    /// <summary>
    /// Returns the bucket (weight) as a Long for the provided key if it exists, otherwise null if it
    /// does not.
    /// </summary>
    public virtual object Get(string key)
    {
        int bucket = normalCompletion.GetBucket(key);
        return bucket == -1 ? null : (object)(long)bucket;
    }

    public override bool Store(DataOutput output)
    {
        lock (this)
        {
            output.WriteVLong(Volatile.Read(ref count));
            if (normalCompletion == null || normalCompletion.FST == null)
            {
                return false;
            }

            normalCompletion.FST.Save(output, output);
            return true;
        }
    }

    public override bool Load(DataInput input)
    {
        lock (this)
        {
            Volatile.Write(ref count, input.ReadVLong());
            this.higherWeightsCompletion = new FSTCompletion(new FST<object>(ReadMetadata(input, NoOutputs.Singleton), input));
            this.normalCompletion = new FSTCompletion(higherWeightsCompletion.FST, false, exactMatchFirst);
            return true;
        }
    }

    public override long RamBytesUsed
    {
        get
        {
            long mem = RamUsageEstimator.ShallowSizeOf(this) + RamUsageEstimator.ShallowSizeOf(normalCompletion) + RamUsageEstimator.ShallowSizeOf(higherWeightsCompletion);
            if (normalCompletion != null)
            {
                mem += normalCompletion.FST.RamBytesUsed;
            }

            if (higherWeightsCompletion != null && (normalCompletion == null || normalCompletion.FST != higherWeightsCompletion.FST))
            {
                // the fst should be shared between the 2 completion instances, don't count it twice
                mem += higherWeightsCompletion.FST.RamBytesUsed;
            }

            return mem;
        }
    }

    public override ICollection<IAccountable> GetChildResources()
    {
        IList<IAccountable> resources = new List<IAccountable>();
        if (normalCompletion != null)
        {
            resources.Add(Accountables.NamedAccountable("fst", normalCompletion.FST));
        }

        if (higherWeightsCompletion != null && (normalCompletion == null || normalCompletion.FST != higherWeightsCompletion.FST))
        {
            resources.Add(Accountables.NamedAccountable("higher weights fst", higherWeightsCompletion.FST));
        }

        return Collections.UnmodifiableList(resources);
    }

    public override long Count => Volatile.Read(ref count);
}
