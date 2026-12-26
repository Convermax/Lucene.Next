using Lucene.Analysis;
using Lucene.Analysis.Shingle;
using Lucene.Analysis.TokenAttributes;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Fst;
using static Lucene.Util.Fst.FST;
using BytesReader = Lucene.Util.Fst.FST.BytesReader;

namespace Lucene.Search.Suggest.Analyzing;

// TODO
//   - test w/ syns
//   - add pruning of low-freq ngrams?

// import java.io.PrintWriter;

/// <summary>
/// <para>
/// Builds an ngram model from the text sent to <see cref="Build(IInputIterator)"/> and predicts based on the last grams-1
/// tokens in the request sent to <see cref="Lookup"/>. This tries to handle the "long tail" of
/// suggestions for when the incoming query is a never before seen query string.
/// </para>
/// <para>
/// Likely this suggester would only be used as a fallback, when the primary suggester fails to
/// find any suggestions.
/// </para>
/// <para>
/// Note that the weight for each suggestion is unused, and the suggestions are the analyzed forms
/// (so your analysis process should normally be very "light").
/// </para>
/// <para>
/// This uses the stupid backoff language model to smooth scores across ngram models; see "Large
/// language models in machine translation",
/// http://citeseerx.ist.psu.edu/viewdoc/summary?doi=10.1.1.76.1126 for details.
/// </para>
/// <para>
/// From <see cref="Lookup"/>, the key of each result is the ngram token; the value is Long.MAX_VALUE *
/// score (fixed point, cast to long). Divide by Long.MAX_VALUE to get the score back, which ranges
/// from 0.0 to 1.0.
/// </para>
/// <para>
/// onlyMorePopular is unused.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FreeTextSuggester : Lookup
{
    /// <summary>
    /// Codec name used in the header for the saved model.
    /// </summary>
    public static readonly string CodecName = "freetextsuggest";

    /// <summary>
    /// Initial version of the saved model file format.
    /// </summary>
    public static readonly int VersionStart = 0;

    /// <summary>
    /// Current version of the saved model file format.
    /// </summary>
    public static readonly int VersionCurrent = VersionStart;

    /// <summary>
    /// By default we use a bigram model.
    /// </summary>
    public static readonly int DefaultGrams = 2;

    // In general this could vary with gram, but the
    // original paper seems to use this constant:
    /// <summary>
    /// The constant used for backoff smoothing; during lookup, this means that if a given trigram did
    /// not occur, and we backoff to the bigram, the overall score will be 0.4 times what the bigram
    /// model would have assigned.
    /// </summary>
    public static readonly double Alpha = 0.4;

    /// <summary>
    /// Holds 1gram, 2gram, 3gram models as a single FST.
    /// </summary>
    private FST<Long> fst;

    /// <summary>
    /// Analyzer that will be used for analyzing suggestions at index time.
    /// </summary>
    private readonly Analyzer indexAnalyzer;

    private long totTokens;

    /// <summary>
    /// Analyzer that will be used for analyzing suggestions at query time.
    /// </summary>
    private readonly Analyzer queryAnalyzer;

    // 2 = bigram, 3 = trigram
    private readonly int grams;

    private readonly byte separator;

    /// <summary>
    /// Number of entries the lookup was built with
    /// </summary>
    private long count = 0;

    /// <summary>
    /// The default character used to join multiple tokens into a single ngram token. The input tokens
    /// produced by the analyzer must not contain this character.
    /// </summary>
    public static readonly byte DefaultSeparator = 0x1e;

    /// <summary>
    /// Instantiate, using the provided analyzer for both indexing and lookup, using bigram model by
    /// default.
    /// </summary>
    public FreeTextSuggester(Analyzer analyzer) : this(analyzer, analyzer, DefaultGrams)
    {
    }

    /// <summary>
    /// Instantiate, using the provided indexing and lookup analyzers, using bigram model by default.
    /// </summary>
    public FreeTextSuggester(Analyzer indexAnalyzer, Analyzer queryAnalyzer) : this(indexAnalyzer, queryAnalyzer, DefaultGrams)
    {
    }

    /// <summary>
    /// Instantiate, using the provided indexing and lookup analyzers, with the specified model (2 =
    /// bigram, 3 = trigram, etc.).
    /// </summary>
    public FreeTextSuggester(Analyzer indexAnalyzer, Analyzer queryAnalyzer, int grams) : this(indexAnalyzer, queryAnalyzer, grams, DefaultSeparator)
    {
    }

    /// <summary>
    /// Instantiate, using the provided indexing and lookup analyzers, and specified model (2 = bigram,
    /// 3 = trigram ,etc.). The separator is passed to <see cref="ShingleFilter.SetTokenSeparator"/> to join
    /// multiple tokens into a single ngram token; it must be an ascii (7-bit-clean) byte. No input
    /// tokens should have this byte, otherwise <c>IllegalArgumentException</c> is thrown.
    /// </summary>
    public FreeTextSuggester(Analyzer indexAnalyzer, Analyzer queryAnalyzer, int grams, byte separator)
    {
        this.grams = grams;
        this.indexAnalyzer = AddShingles(indexAnalyzer);
        this.queryAnalyzer = AddShingles(queryAnalyzer);
        if (grams < 1)
        {
            throw new ArgumentException("grams must be >= 1");
        }

        if ((separator & 0x80) != 0)
        {
            throw new ArgumentException("separator must be simple ascii character");
        }

        this.separator = separator;
    }

    /// <summary>
    /// Returns byte size of the underlying FST.
    /// </summary>
    public override long RamBytesUsed
    {
        get
        {
            if (fst == null)
            {
                return 0;
            }

            return fst.RamBytesUsed;
        }
    }

    public override ICollection<IAccountable> GetChildResources()
    {
        if (fst == null)
        {
            return Collections.EmptyList<IAccountable>();
        }
        else
        {
            return Collections.SingletonList(Accountables.NamedAccountable("fst", fst));
        }
    }

    private Analyzer AddShingles(Analyzer other)
    {
        if (grams == 1)
        {
            return other;
        }
        else
        {
            // TODO: use ShingleAnalyzerWrapper?
            // Tack on ShingleFilter to the end, to generate token ngrams:
            return new AnonymousAnalyzerWrapper(this, other);
        }
    }

    private sealed class AnonymousAnalyzerWrapper(FreeTextSuggester pclass, Analyzer other) : AnalyzerWrapper(other.ReuseStrategy)
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return other;
        }

        protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
        {
            ShingleFilter shingles = new ShingleFilter(components.GetTokenStream(), 2, pclass.grams);
            shingles.SetTokenSeparator(char.ToString((char)pclass.separator));
            return new TokenStreamComponents(components.Source, shingles);
        }
    }

    public override void Build(IInputIterator iterator)
    {
        Build(iterator, IndexWriterConfig.DefaultRamBufferSizeMb);
    }

    /// <summary>
    /// Build the suggest index, using up to the specified amount of temporary RAM while building. Note
    /// that the weights for the suggestions are ignored.
    /// </summary>
    public virtual void Build(IInputIterator iterator, double ramBufferSizeMB)
    {
        if (iterator.HasPayloads())
        {
            throw new ArgumentException("this suggester doesn't support payloads");
        }

        if (iterator.HasContexts())
        {
            throw new ArgumentException("this suggester doesn't support contexts");
        }

        IndexWriterConfig iwc = new IndexWriterConfig(indexAnalyzer);
        iwc.OpenMode = OpenMode.Create;
        iwc.RAMBufferSizeMB = ramBufferSizeMB;

        string prefix = GetType().GetSimpleName();
        FileSystemInfo tempIndexPath = Files.CreateTempDirectory(prefix + ".index.");
        try
        {
            using (Directory dir = FSDirectory.Open(tempIndexPath))
            using (IndexWriter writer = new IndexWriter(dir, iwc))
            {
                FieldType ft = new FieldType(TextField.TypeNotStored);
                // TODO: if only we had IndexOptions.TERMS_ONLY...
                ft.IndexOptions = IndexOptions.DocsAndFreqs;
                ft.OmitNorms = true;
                ft.Freeze();

                Document doc = new Document();
                Field field = new Field("body", "", ft);
                doc.Add(field);

                totTokens = 0;

                long newCount = 0;
                while (true)
                {
                    BytesRef surfaceForm = iterator.Next();
                    if (surfaceForm == null)
                    {
                        break;
                    }

                    field.SetStringValue(surfaceForm.Utf8ToString());
                    writer.AddDocument(doc);
                    newCount++;
                }

                using (IndexReader reader = DirectoryReader.Open(writer))
                {
                    Terms terms = MultiTerms.GetTerms(reader, "body");
                    if (terms == null)
                    {
                        throw new ArgumentException("need at least one suggestion");
                    }

                    // Move all ngrams into an FST:
                    TermsEnum termsEnum = terms.GetIterator();

                    Outputs<Long> outputs = PositiveIntOutputs.Singleton;
                    FSTCompiler<Long> fstCompiler = new FSTCompiler.Builder<Long>(FST.InputType.Byte1, outputs).Build();

                    IntsRefBuilder scratchInts = new IntsRefBuilder();
                    while (true)
                    {
                        BytesRef term = termsEnum.Next();
                        if (term == null)
                        {
                            break;
                        }

                        int ngramCount = CountGrams(term);
                        if (ngramCount > grams)
                        {
                            throw new ArgumentException("tokens must not contain separator byte; got token=" + term + " but gramCount=" + ngramCount + ", which is greater than expected max ngram size=" + grams);
                        }

                        if (ngramCount == 1)
                        {
                            totTokens += termsEnum.TotalTermFreq;
                        }

                        fstCompiler.Add(Lucene.Util.Fst.Util.ToIntsRef(term, scratchInts), EncodeWeight(termsEnum.TotalTermFreq));
                    }

                    FST<Long> newFst = Lucene.Util.Fst.FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.FSTReader);
                    if (newFst == null)
                    {
                        throw new ArgumentException("need at least one suggestion");
                    }

                    fst = newFst;
                    Volatile.Write(ref count, newCount);

                    // System.out.println("FST: " + fst.getNodeCount() + " nodes");

                    /*
                    PrintWriter pw = new PrintWriter("/x/tmp/out.dot");
                    Util.toDot(fst, pw, true, true);
                    pw.close();
                    */

                    // Writer was only temporary, to count up bigrams,
                    // which we transferred to the FST, so now we
                    // rollback:
                    writer.Rollback();
                }
            }
        }
        finally
        {
            IOUtils.Rm(tempIndexPath);
        }
    }

    public override bool Store(DataOutput output)
    {
        CodecUtil.WriteHeader(output, CodecName, VersionCurrent);
        output.WriteVLong(Volatile.Read(ref count));
        output.WriteByte(separator);
        output.WriteVInt(grams);
        output.WriteVLong(totTokens);
        fst.Save(output, output);
        return true;
    }

    public override bool Load(DataInput input)
    {
        CodecUtil.CheckHeader(input, CodecName, VersionStart, VersionStart);
        Volatile.Write(ref count, input.ReadVLong());
        byte separatorOrig = input.ReadByte();
        if (separatorOrig != separator)
        {
            throw new InvalidOperationException("separator=" + separator + " is incorrect: original model was built with separator=" + separatorOrig);
        }

        int gramsOrig = input.ReadVInt();
        if (gramsOrig != grams)
        {
            throw new InvalidOperationException("grams=" + grams + " is incorrect: original model was built with grams=" + gramsOrig);
        }

        totTokens = input.ReadVLong();

        fst = new FST<Long>(ReadMetadata(input, PositiveIntOutputs.Singleton), input);

        return true;
    }

    public override IList<LookupResult> DoLookup(string key, /* ignored */ bool onlyMorePopular, int num)
    {
        return DoLookup(key, null, onlyMorePopular, num);
    }

    /// <summary>
    /// Lookup, without any context.
    /// </summary>
    public virtual IList<LookupResult> DoLookup(string key, int num)
    {
        return DoLookup(key, null, true, num);
    }

    public override IList<LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, /* ignored */ bool onlyMorePopular, int num)
    {
        try
        {
            return DoLookup(key, contexts, num);
        }
        catch (IOException ioe)
        {
            // bogus:
            throw new Exception(ioe.Message, ioe);
        }
    }

    public override long Count => Volatile.Read(ref count);

    private int CountGrams(BytesRef token)
    {
        int count = 1;
        for (int i = 0; i < token.Length; i++)
        {
            if (token.Bytes[token.Offset + i] == separator)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Retrieve suggestions.
    /// </summary>
    public virtual IList<LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, int num)
    {
        if (contexts != null)
        {
            throw new ArgumentException("this suggester doesn't support contexts");
        }

        if (fst == null)
        {
            throw new InvalidOperationException("Lookup not supported at this time");
        }

        using (TokenStream ts = queryAnalyzer.GetTokenStream("", key.ToString()))
        {
            ITermToBytesRefAttribute termBytesAtt = ts.AddAttribute<ITermToBytesRefAttribute>();
            IOffsetAttribute offsetAtt = ts.AddAttribute<IOffsetAttribute>();
            IPositionLengthAttribute posLenAtt = ts.AddAttribute<IPositionLengthAttribute>();
            IPositionIncrementAttribute posIncAtt = ts.AddAttribute<IPositionIncrementAttribute>();
            ts.Reset();

            BytesRefBuilder[] lastTokens = new BytesRefBuilder[grams];
            // System.out.println("lookup: key='" + key + "'");

            // Run full analysis, but save only the
            // last 1gram, last 2gram, etc.:
            int maxEndOffset = -1;
            bool sawRealToken = false;
            while (ts.IncrementToken())
            {
                BytesRef tokenBytes = termBytesAtt.BytesRef;
                sawRealToken |= tokenBytes.Length > 0;
                // TODO: this is somewhat iffy; today, ShingleFilter
                // sets posLen to the gram count; maybe we should make
                // a separate dedicated att for this?
                int gramCount = posLenAtt.PositionLength;

                if (Asserts.Enabled && !(gramCount <= grams))
                    throw new InvalidOperationException("gramCount<=grams");

                // Safety: make sure the recalculated count "agrees":
                if (CountGrams(tokenBytes) != gramCount)
                {
                    throw new ArgumentException("tokens must not contain separator byte; got token=" + tokenBytes + " but gramCount=" + gramCount + " does not match recalculated count=" + CountGrams(tokenBytes));
                }

                maxEndOffset = Math.Max(maxEndOffset, offsetAtt.EndOffset);
                BytesRefBuilder b = new BytesRefBuilder();
                b.Append(tokenBytes);
                lastTokens[gramCount - 1] = b;
            }

            ts.End();

            if (!sawRealToken)
            {
                throw new ArgumentException("no tokens produced by analyzer, or the only tokens were empty strings");
            }

            // Carefully fill last tokens with _ tokens;
            // ShingleFilter apparently won't emit "only hole"
            // tokens:
            int endPosInc = posIncAtt.PositionIncrement;

            // Note this will also be true if input is the empty
            // string (in which case we saw no tokens and
            // maxEndOffset is still -1), which in fact works out OK
            // because we fill the unigram with an empty BytesRef
            // below:
            bool lastTokenEnded = offsetAtt.EndOffset > maxEndOffset || endPosInc > 0;
            // System.out.println("maxEndOffset=" + maxEndOffset + " vs " + offsetAtt.endOffset());
            if (lastTokenEnded)
            {
                // System.out.println("  lastTokenEnded");
                // If user hit space after the last token, then
                // "upgrade" all tokens.  This way "foo " will suggest
                // all bigrams starting w/ foo, and not any unigrams
                // starting with "foo":
                for (int i = grams - 1; i > 0; i--)
                {
                    BytesRefBuilder token = lastTokens[i - 1];
                    if (token == null)
                    {
                        continue;
                    }

                    token.Append(separator);
                    lastTokens[i] = token;
                }

                lastTokens[0] = new BytesRefBuilder();
            }

            Arc<Long> arc = new Arc<Long>();

            BytesReader bytesReader = fst.GetBytesReader();

            // Try highest order models first, and if they return
            // results, return that; else, fallback:
            double backoff = 1.0;

            IList<LookupResult> results = new List<LookupResult>(num);

            // We only add a given suffix once, from the highest
            // order model that saw it; for subsequent lower order
            // models we skip it:
            HashSet<BytesRef> seen = new HashSet<BytesRef>();

            for (int gram = grams - 1; gram >= 0; gram--)
            {
                BytesRefBuilder token = lastTokens[gram];
                // Don't make unigram predictions from empty string:
                if (token == null || (token.Length == 0 && key.Length > 0))
                {
                    // Input didn't have enough tokens:
                    // System.out.println("  gram=" + gram + ": skip: not enough input");
                    continue;
                }

                if (endPosInc > 0 && gram <= endPosInc)
                {
                    // Skip hole-only predictions; in theory we
                    // shouldn't have to do this, but we'd need to fix
                    // ShingleFilter to produce only-hole tokens:
                    // System.out.println("  break: only holes now");
                    break;
                }

                // System.out.println("try " + (gram+1) + " gram token=" + token.utf8ToString());

                // TODO: we could add fuzziness here
                // match the prefix portion exactly
                // PairOutputs<Long, BytesRef>.Pair<Long, BytesRef> prefixOutput = null;
                Long prefixOutput = null;
                try
                {
                    prefixOutput = LookupPrefix(fst, bytesReader, token.Get(), arc);
                }
                catch (IOException bogus)
                {
                    throw new Exception(bogus.Message, bogus);
                }
                // System.out.println("  prefixOutput=" + prefixOutput);
                if (prefixOutput == null)
                {
                    // This model never saw this prefix, e.g. the
                    // trigram model never saw context "purple mushroom"
                    backoff *= Alpha;
                    continue;
                }

                // TODO: we could do this division at build time, and
                // bake it into the FST?

                // Denominator for computing scores from current
                // model's predictions:
                long contextCount = totTokens;

                BytesRef lastTokenFragment = null;

                for (int i = token.Length - 1; i >= 0; i--)
                {
                    if (token.ByteAt(i) == separator)
                    {
                        BytesRef context = new BytesRef(token.Bytes, 0, i);
                        Long output = Lucene.Util.Fst.Util.Get(fst, Lucene.Util.Fst.Util.ToIntsRef(context, new IntsRefBuilder()));
                        if (Asserts.Enabled && !(output != null))
                            throw new InvalidOperationException("output!=null");
                        contextCount = DecodeWeight(output);
                        lastTokenFragment = new BytesRef(token.Bytes, i + 1, token.Length - i - 1);
                        break;
                    }
                }

                BytesRefBuilder finalLastToken = new BytesRefBuilder();
                if (lastTokenFragment == null)
                {
                    finalLastToken.CopyBytes(token.Get());
                }
                else
                {
                    finalLastToken.CopyBytes(lastTokenFragment);
                }

                CharsRefBuilder spare = new CharsRefBuilder();

                // complete top-N
                Lucene.Util.Fst.Util.TopResults<Long> completions = null;
                try
                {
                    // Because we store multiple models in one FST
                    // (1gram, 2gram, 3gram), we must restrict the
                    // search so that it only considers the current
                    // model.  For highest order model, this is not
                    // necessary since all completions in the FST
                    // must be from this model, but for lower order
                    // models we have to filter out the higher order
                    // ones:

                    // Must do num+seen.size() for queue depth because we may
                    // reject up to seen.size() paths in acceptResult():
                    Lucene.Util.Fst.Util.TopNSearcher<Long> searcher = new AnonymousTopNSearcher(this, finalLastToken, seen, num);

                    // since this search is initialized with a single start node
                    // it is okay to start with an empty input path here
                    searcher.AddStartPaths(arc, prefixOutput, true, new IntsRefBuilder());

                    completions = searcher.Search();
                    if (Asserts.Enabled && !completions.IsComplete)
                        throw new InvalidOperationException("completions.IsComplete");
                }
                catch (IOException bogus)
                {
                    throw new Exception(bogus.Message, bogus);
                }

                int prefixLength = token.Length;

                BytesRefBuilder suffix = new BytesRefBuilder();
                // System.out.println("    " + completions.length + " completions");
                foreach (Lucene.Util.Fst.Util.Result<Long> completion in completions)
                {
                    token.Length = prefixLength;
                    // append suffix
                    Lucene.Util.Fst.Util.ToBytesRef(completion.Input, suffix);
                    token.Append(suffix);

                    // System.out.println("    completion " + token.utf8ToString());

                    // Skip this path if a higher-order model already
                    // saw/predicted its last token:
                    BytesRef lastToken = token.Get();
                    for (int i = token.Length - 1; i >= 0; i--)
                    {
                        if (token.ByteAt(i) == separator)
                        {
                            if (Asserts.Enabled && !(token.Length - i - 1 > 0))
                                throw new InvalidOperationException("token.Length-i-1>0");
                            lastToken = new BytesRef(token.Bytes, i + 1, token.Length - i - 1);
                            break;
                        }
                    }

                    if (seen.Contains(lastToken))
                    {
                        // System.out.println("      skip dup " + lastToken.utf8ToString());
                        continue;
                    }

                    seen.Add(BytesRef.DeepCopyOf(lastToken));
                    spare.CopyUTF8Bytes(token.Get());
                    LookupResult result = new LookupResult(spare.ToString(), (long)(long.MaxValue * backoff * ((double)DecodeWeight(completion.Output)) / contextCount));
                    results.Add(result);
                    if (Asserts.Enabled && !(results.Count == seen.Count))
                        throw new InvalidOperationException("results.Count==seen.Count");
                    // System.out.println("  add result=" + result);
                }

                backoff *= Alpha;
            }

            Collections.Sort(results, Comparer<LookupResult>.Create((a, b) =>
            {
                if (a.Value > b.Value)
                {
                    return -1;
                }
                else if (a.Value < b.Value)
                {
                    return 1;
                }
                else
                {
                    // Tie break by UTF16 sort order:
                    return string.CompareOrdinal(a.Key, b.Key);
                }
            }));

            if (results.Count > num)
            {
                results.SubList(num, results.Count).Clear();
            }

            return results;
        }
    }

    private sealed class AnonymousTopNSearcher(FreeTextSuggester pclass, BytesRefBuilder finalLastToken, HashSet<BytesRef> seen, int num) : Lucene.Util.Fst.Util.TopNSearcher<Long>(pclass.fst, num, num + seen.Count, Comparer<Long>.Default)
    {
        internal BytesRefBuilder scratchBytes = new BytesRefBuilder();

        protected override void AddIfCompetitive(Lucene.Util.Fst.Util.FSTPath<Long> path)
        {
            if (path.Arc.Label != pclass.separator)
            {
                // System.out.println("    keep path: " + Util.toBytesRef(path.Input, new
                // BytesRef()).utf8ToString() + "; " + path + "; arc=" + path.arc);
                base.AddIfCompetitive(path);
            }
            else
            {
                // System.out.println("    prevent path: " + Util.toBytesRef(path.Input, new
                // BytesRef()).utf8ToString() + "; " + path + "; arc=" + path.arc);
            }
        }

        protected override bool AcceptResult(IntsRef input, Long output)
        {
            Lucene.Util.Fst.Util.ToBytesRef(input, scratchBytes);
            finalLastToken.Grow(finalLastToken.Length + scratchBytes.Length);
            int lenSav = finalLastToken.Length;
            finalLastToken.Append(scratchBytes);
            // System.out.println("    accept? input='" + scratchBytes.utf8ToString() + "';
            // lastToken='" + finalLastToken.utf8ToString() + "'; return " +
            // (seen.contains(finalLastToken) == false));
            bool ret = seen.Contains(finalLastToken.Get()) == false;

            finalLastToken.Length = lenSav;
            return ret;
        }
    }

    /// <summary>
    /// weight -&gt; cost
    /// </summary>
    private long EncodeWeight(long ngramCount)
    {
        return long.MaxValue - ngramCount;
    }

    /// <summary>
    /// cost -&gt; weight
    /// </summary>
    // private long decodeWeight(PairOutputs<Long, BytesRef>.Pair<Long, BytesRef> output) {
    private long DecodeWeight(Long output)
    {
        if (Asserts.Enabled && !(output != null))
            throw new InvalidOperationException("output!=null");
        return (int)(long.MaxValue - output.LongValue);
    }

    // NOTE: copied from WFSTCompletionLookup & tweaked
    private Long LookupPrefix(FST<Long> fst, FST.BytesReader bytesReader, BytesRef scratch, Arc<Long> arc)
    {
        Long output = fst.Outputs.NoOutput;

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
                output = fst.Outputs.Add(output, arc.Output);
            }
        }

        return output;
    }

    /// <summary>
    /// Returns the weight associated with an input string, or null if it does not exist.
    /// </summary>
    public virtual object Get(string key)
    {
        throw new NotSupportedException();
    }
}
