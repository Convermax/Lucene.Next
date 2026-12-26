using Lucene.Search.Suggest.Analyzing;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
using static Lucene.Search.Suggest.Documents.NRTSuggester.PayLoadProcessor;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// NRTSuggester executes Top N search on a weighted FST specified by a <see cref="CompletionScorer"/>
/// </para>
/// <para>
/// See <see cref="Lookup(CompletionScorer, IBits, TopSuggestDocsCollector)"/> for more implementation
/// details.
/// </para>
/// <para>
/// FST Format:
/// </para>
/// <list type="bullet">
/// <item><description>Input: analyzed forms of input terms</description></item>
/// <item><description>Output: Pair&lt;Long, BytesRef&gt; containing weight, surface form and docID</description></item>
/// </list>
/// <para>
/// NOTE:
/// </para>
/// <list type="bullet">
/// <item><description>having too many deletions or using a very restrictive filter can make the search
///       inadmissible due to over-pruning of potential paths. See <see cref="CompletionScorer.Accept(int, IBits)"/></description></item>
/// <item><description>when matched documents are arbitrarily filtered (<see cref="CompletionScorer.filtered"/> set to
///       <c>true</c>, it is assumed that the filter will roughly filter out half the number of
///       documents that match the provided automaton</description></item>
/// <item><description>lookup performance will degrade as more accepted completions lead to filtered out documents</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class NRTSuggester : IAccountable
{
    /// <summary>
    /// FST&lt;Weight,Surface&gt;: input is the analyzed form, with a null byte between terms and a <see cref="NRTSuggesterBuilder.EndByte"/> to denote the end of the input weight is a long surface is the
    /// original, unanalyzed form followed by the docID
    /// </summary>
    private readonly FST<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fst;

    /// <summary>
    /// Highest number of analyzed paths we saw for any single input surface form. This can be &gt; 1,
    /// when index analyzer creates graphs or if multiple surface form(s) yields the same analyzed form
    /// </summary>
    private readonly int maxAnalyzedPathsPerOutput;

    /// <summary>
    /// Separator used between surface form and its docID in the FST output
    /// </summary>
    private readonly int payloadSep;

    /// <summary>
    /// <para>
    /// Maximum queue depth for TopNSearcher
    /// </para>
    /// <para>
    /// NOTE: value should be &lt;= Integer.MAX_VALUE
    /// </para>
    /// </summary>
    private static readonly long MaxTopNQueueSize = 5000;

    private NRTSuggester(FST<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fst, int maxAnalyzedPathsPerOutput, int payloadSep)
    {
        this.fst = fst;
        this.maxAnalyzedPathsPerOutput = maxAnalyzedPathsPerOutput;
        this.payloadSep = payloadSep;
    }

    public long RamBytesUsed => fst == null ? 0 : fst.RamBytesUsed;

    public ICollection<IAccountable> GetChildResources()
    {
        return Collections.EmptyList<IAccountable>();
    }

    /// <summary>
    /// <para>
    /// Collects at most <see cref="TopSuggestDocsCollector.CountToCollect"/> completions that match the
    /// provided <see cref="CompletionScorer"/>.
    /// </para>
    /// <para>
    /// The <see cref="CompletionScorer.automaton"/> is intersected with the <see cref="Fst"/>. <see cref="CompletionScorer.weight"/> is used to compute boosts and/or extract context for each matched
    /// partial paths. A top N search is executed on <see cref="Fst"/> seeded with the matched partial
    /// paths. Upon reaching a completed path, <see cref="CompletionScorer.Accept(int, IBits)"/> and <see cref="CompletionScorer.Score(float, float)"/> is used on the document id, index weight and query boost
    /// to filter and score the entry, before being collected via <see cref="TopSuggestDocsCollector.Collect(int, string, string, float)"/>
    /// </para>
    /// </summary>
    public void Lookup(CompletionScorer scorer, IBits acceptDocs, TopSuggestDocsCollector collector)
    {
        double liveDocsRatio = CalculateLiveDocRatio(scorer.reader.NumDocs, scorer.reader.MaxDoc);
        if (liveDocsRatio == -1)
        {
            return;
        }

        IList<FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>> prefixPaths = FSTUtil.IntersectPrefixPaths(scorer.automaton, fst);
        // The topN is increased by a factor of # of intersected path
        // to ensure search admissibility. For example, one suggestion can
        // have multiple contexts, resulting in num_context paths for the
        // suggestion instead of 1 in the FST. When queried for the suggestion,
        // the topN value ensures that all paths to the suggestion are evaluated
        // (in case of a match all context query).
        // Note that collectors will early terminate as soon as enough suggestions
        // have been collected, regardless of the set topN value. This value is the
        // maximum number of suggestions that can be collected.
        int topN = collector.CountToCollect * prefixPaths.Count;
        int queueSize = GetMaxTopNSearcherQueueSize(topN, scorer.reader.NumDocs, liveDocsRatio, scorer.filtered);
        CharsRefBuilder spare = new CharsRefBuilder();

        Lucene.Util.Fst.Util.TopNSearcher<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> searcher = new AnonymousTopNSearcher(this, collector, spare, scorer, acceptDocs, topN, queueSize);

        foreach (FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> path in prefixPaths)
        {
            scorer.weight.SetNextMatch(path.Input.Get());
            BytesRef output = path.Output.Output2;
            int payload = -1;
            if (collector.DoSkipDuplicates())
            {
                for (int j = 0; j < output.Length; j++)
                {
                    if (output.Bytes[output.Offset + j] == payloadSep)
                    {
                        // Important to cache this, else we have a possibly O(N^2) cost where N is the length of
                        // suggestions
                        payload = j;
                        break;
                    }
                }
            }

            searcher.AddStartPaths(path.FstNode, path.Output, false, path.Input, scorer.weight.Boost(), scorer.weight.Context(), payload);
        }
        // hits are also returned by search()
        // we do not use it, instead collect at acceptResult
        searcher.Search();
        // search admissibility is not guaranteed
        // see comment on getMaxTopNSearcherQueueSize
        // assert  search.isComplete;
    }

    private sealed class AnonymousTopNSearcher(NRTSuggester pclass, TopSuggestDocsCollector collector, CharsRefBuilder spare, CompletionScorer scorer, IBits acceptDocs, int topN, int queueSize) : Lucene.Util.Fst.Util.TopNSearcher<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>(pclass.fst, topN, queueSize, Comparer<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>.Create((o1, o2) => o1.Output1.CompareTo(o2.Output1)), new ScoringPathComparator(scorer))
    {
        private readonly ByteArrayDataInput scratchInput = new ByteArrayDataInput();

        protected override bool AcceptPartialPath(Lucene.Util.Fst.Util.FSTPath<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> path)
        {
            if (collector.DoSkipDuplicates())
            {
                // We are removing dups
                if (path.Payload == -1)
                {
                    // This path didn't yet see the complete surface form; let's see if it just did with
                    // the arc output we just added:
                    BytesRef arcOutput = path.Arc.Output.Output2;
                    BytesRef output = path.Output.Output2;
                    for (int i = 0; i < arcOutput.Length; i++)
                    {
                        if (arcOutput.Bytes[arcOutput.Offset + i] == pclass.payloadSep)
                        {
                            // OK this arc that the path was just extended by contains the payloadSep, so we
                            // now have a full surface form in this path
                            path.Payload = output.Length - arcOutput.Length + i;
                            if (Asserts.Enabled && !(output.Bytes[output.Offset + path.Payload] == pclass.payloadSep))
                                throw new InvalidOperationException("output.Bytes[output.Offset+path.Payload]==pclass.payloadSep");
                            break;
                        }
                    }
                }

                if (path.Payload != -1)
                {
                    BytesRef output = path.Output.Output2;
                    spare.CopyUTF8Bytes(output.Bytes, output.Offset, path.Payload);
                    if (collector.seenSurfaceForms.Contains(spare.Chars, 0, spare.Length))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        protected override bool AcceptResult(Lucene.Util.Fst.Util.FSTPath<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> path)
        {
            BytesRef output = path.Output.Output2;
            int payloadSepIndex;
            if (path.Payload != -1)
            {
                payloadSepIndex = path.Payload;
                spare.CopyUTF8Bytes(output.Bytes, output.Offset, payloadSepIndex);
            }
            else
            {
                if (Asserts.Enabled && !(collector.DoSkipDuplicates() == false))
                    throw new InvalidOperationException("collector.DoSkipDuplicates()==false");
                payloadSepIndex = ParseSurfaceForm(output, pclass.payloadSep, spare);
            }

            scratchInput.Reset(output.Bytes, output.Offset + payloadSepIndex + 1, output.Length - payloadSepIndex - 1);
            int docID = scratchInput.ReadVInt();

            if (!scorer.Accept(docID, acceptDocs))
            {
                return false;
            }

            if (collector.DoSkipDuplicates())
            {
                // now record that we've seen this surface form:
                char[] key = new char[spare.Length];
                Array.Copy(spare.Chars, 0, key, 0, spare.Length);
                if (collector.seenSurfaceForms.Contains(key))
                {
                    // we already collected a higher scoring document with this key, in this segment:
                    return false;
                }

                collector.seenSurfaceForms.Add(key);
            }

            try
            {
                float score = scorer.Score((float)Decode(path.Output.Output1), path.Boost);
                collector.Collect(docID, spare.ToString(), path.Context, score);
                return true;
            }
            catch (IOException e)
            {
                throw new Exception(e.Message, e);
            }
        }
    }

    /// <summary>
    /// Compares partial completion paths using <see cref="CompletionScorer.Score(float, float)"/>, breaks
    /// ties comparing path inputs
    /// </summary>
    private record ScoringPathComparator(CompletionScorer Scorer) : IComparer<Lucene.Util.Fst.Util.FSTPath<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>>
    {
        public virtual int Compare(Lucene.Util.Fst.Util.FSTPath<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> first, Lucene.Util.Fst.Util.FSTPath<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> second)
        {
            int cmp = FloatUtils.Compare(Scorer.Score((float)Decode(second.Output.Output1), second.Boost), Scorer.Score((float)Decode(first.Output.Output1), first.Boost));
            return (cmp != 0) ? cmp : first.Input.Get().CompareTo(second.Input.Get());
        }
    }

    /// <summary>
    /// <para>
    /// Simple heuristics to try to avoid over-pruning potential suggestions by the TopNSearcher. Since
    /// suggestion entries can be rejected if they belong to a deleted document, the length of the
    /// TopNSearcher queue has to be increased by some factor, to account for the filtered out
    /// suggestions. This heuristic will try to make the searcher admissible, but the search can still
    /// lead to over-pruning
    /// </para>
    /// <para>
    /// If a <c>filter</c> is applied, the queue size is increased by half the number of live
    /// documents.
    /// </para>
    /// <para>
    /// The maximum queue size is <see cref="MaxTopNQueueSize"/>
    /// </para>
    /// </summary>
    private int GetMaxTopNSearcherQueueSize(int topN, int numDocs, double liveDocsRatio, bool filterEnabled)
    {
        long maxQueueSize = topN * (long)maxAnalyzedPathsPerOutput;
        // liveDocRatio can be at most 1.0 (if no docs were deleted)
        if (Asserts.Enabled && !(liveDocsRatio <= 1.0D))
            throw new InvalidOperationException("liveDocsRatio<=1.0D");
        maxQueueSize = (long)(maxQueueSize / liveDocsRatio);
        if (filterEnabled)
        {
            maxQueueSize = maxQueueSize + (numDocs / 2);
        }

        return (int)Math.Min(MaxTopNQueueSize, maxQueueSize);
    }

    private static double CalculateLiveDocRatio(int numDocs, int maxDocs)
    {
        return (numDocs > 0) ? ((double)numDocs / maxDocs) : -1;
    }

    /// <summary>
    /// Loads a <see cref="NRTSuggester"/> from <see cref="Lucene.Store.IndexInput"/>
    /// </summary>
    internal static NRTSuggester Load(IndexInput input)
    {
        FST<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fst;
        PairOutputs<Long, BytesRef> outputs = new PairOutputs<Long, BytesRef>(PositiveIntOutputs.Singleton, ByteSequenceOutputs.Singleton);
        FST.FSTMetadata<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fstMetadata = Lucene.Util.Fst.FST.ReadMetadata(input, outputs);
        OffHeapFSTStore<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> store = new OffHeapFSTStore<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>(input, input.FilePointer, fstMetadata);
        fst = Lucene.Util.Fst.FST.FromFSTReader(fstMetadata, store);
        input.SkipBytes(store.Count);

        /* read some meta info */
        int maxAnalyzedPathsPerOutput = input.ReadVInt();
        /*
        * Label used to denote the end of an input in the FST and
        * the beginning of dedup bytes
        */
        input.ReadVInt(); // endByte
        int payloadSep = input.ReadVInt();
        return new NRTSuggester(fst, maxAnalyzedPathsPerOutput, payloadSep);
    }

    internal static long Encode(long input)
    {
        if (input < 0 || input > int.MaxValue)
        {
            throw new NotSupportedException("cannot encode value: " + input);
        }

        return int.MaxValue - input;
    }

    internal static long Decode(long output)
    {
        if (Asserts.Enabled && !(output >= 0 && output <= int.MaxValue))
            throw new InvalidOperationException("decoded output: " + output + " is not within 0 and Integer.MAX_VALUE");
        return int.MaxValue - output;
    }

    /// <summary>
    /// Helper to encode/decode payload (surface + PAYLOAD_SEP + docID) output
    /// </summary>
    internal sealed class PayLoadProcessor
    {
        private static readonly int MaxDocIdLenWithSep = 6; // vint takes at most 5 bytes

        internal static int ParseSurfaceForm(BytesRef output, int payloadSep, CharsRefBuilder spare)
        {
            int surfaceFormLen = -1;
            for (int i = 0; i < output.Length; i++)
            {
                if (output.Bytes[output.Offset + i] == payloadSep)
                {
                    surfaceFormLen = i;
                    break;
                }
            }

            if (Asserts.Enabled && !(surfaceFormLen != -1))
                throw new InvalidOperationException("no payloadSep found, unable to determine surface form");
            spare.CopyUTF8Bytes(output.Bytes, output.Offset, surfaceFormLen);
            return surfaceFormLen;
        }

        internal static BytesRef Make(BytesRef surface, int docID, int payloadSep)
        {
            int len = surface.Length + MaxDocIdLenWithSep;
            byte[] buffer = new byte[len];
            ByteArrayDataOutput output = new ByteArrayDataOutput(buffer);
            output.WriteBytes(surface.Bytes, surface.Length - surface.Offset);
            output.WriteByte((byte)payloadSep);
            output.WriteVInt(docID);
            return new BytesRef(buffer, 0, output.Position);
        }
    }
}
