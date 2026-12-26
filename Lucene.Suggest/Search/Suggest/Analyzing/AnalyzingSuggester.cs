using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Fst;
using static Lucene.Util.Automaton.Operations;
using BytesReader = Lucene.Util.Fst.FST.BytesReader;

namespace Lucene.Search.Suggest.Analyzing;

/// <summary>
/// <para>
/// Suggester that first analyzes the surface form, adds the analyzed form to a weighted FST, and
/// then does the same thing at lookup time. This means lookup is based on the analyzed form while
/// suggestions are still the surface form(s).
/// </para>
/// <para>
/// This can result in powerful suggester functionality. For example, if you use an analyzer
/// removing stop words, then the partial text "ghost chr..." could see the suggestion "The Ghost of
/// Christmas Past". Note that position increments MUST NOT be preserved for this example to work, so
/// you should call the constructor with <c>preservePositionIncrements</c> parameter set to
/// false
/// </para>
/// <para>
/// If SynonymFilter is used to map wifi and wireless network to hotspot then the partial text
/// "wirele..." could suggest "wifi router". Token normalization like stemmers, accent removal, etc.,
/// would allow suggestions to ignore such variations.
/// </para>
/// <para>
/// When two matching suggestions have the same weight, they are tie-broken by the analyzed form.
/// If their analyzed form is the same then the order is undefined.
/// </para>
/// <para>
/// There are some limitations:
/// </para>
/// <list type="bullet">
/// <item><description>A lookup from a query like "net" in English won't be any different than "net " (ie, user
///       added a trailing space) because analyzers don't reflect when they've seen a token separator
///       and when they haven't.</description></item>
/// <item><description>If you're using <c>StopFilter</c>, and the user will type "fast apple", but so far all
///       they've typed is "fast a", again because the analyzer doesn't convey whether it's seen a
///       token separator after the "a", <c>StopFilter</c> will remove that "a" causing far more
///       matches than you'd expect.</description></item>
/// <item><description>Lookups with the empty string return no results instead of all results.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class AnalyzingSuggester : Lookup
{
    /// <summary>
    /// FST&lt;Weight,Surface&gt;: input is the analyzed form, with a null byte between terms weights
    /// are encoded as costs: (Integer.MAX_VALUE-weight) surface is the original, unanalyzed form.
    /// </summary>
    private FST<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fst = null;

    /// <summary>
    /// Analyzer that will be used for analyzing suggestions at index time.
    /// </summary>
    private readonly Analyzer indexAnalyzer;

    /// <summary>
    /// Analyzer that will be used for analyzing suggestions at query time.
    /// </summary>
    private readonly Analyzer queryAnalyzer;

    /// <summary>
    /// True if exact match suggestions should always be returned first.
    /// </summary>
    private readonly bool exactFirst;

    /// <summary>
    /// True if separator between tokens should be preserved.
    /// </summary>
    private readonly bool preserveSep;

    /// <summary>
    /// Include this flag in the options parameter to <see cref="AnalyzingSuggester(Directory, string, Analyzer, Analyzer, int, int, int, bool)"/> to always return
    /// the exact match first, regardless of score. This has no performance impact but could result in
    /// low-quality suggestions.
    /// </summary>
    public static readonly int ExactFirst = 1;

    /// <summary>
    /// Include this flag in the options parameter to <see cref="AnalyzingSuggester(Directory, string, Analyzer, Analyzer, int, int, int, bool)"/> to preserve token
    /// separators when matching.
    /// </summary>
    public static readonly int PreserveSep = 2;

    /// <summary>
    /// Represents the separation between tokens, if PRESERVE_SEP was specified
    /// </summary>
    private static readonly int SepLabel = '\u001F';

    /// <summary>
    /// Marks end of the analyzed input and start of dedup byte.
    /// </summary>
    private static readonly int EndByte = 0x0;

    /// <summary>
    /// Maximum number of dup surface forms (different surface forms for the same analyzed form).
    /// </summary>
    private readonly int maxSurfaceFormsPerAnalyzedForm;

    /// <summary>
    /// Maximum graph paths to index for a single analyzed surface form. This only matters if your
    /// analyzer makes lots of alternate paths (e.g. contains SynonymFilter).
    /// </summary>
    private readonly int maxGraphExpansions;

    private readonly Directory tempDir;
    private readonly string tempFileNamePrefix;

    /// <summary>
    /// Highest number of analyzed paths we saw for any single input surface form. For analyzers that
    /// never create graphs this will always be 1.
    /// </summary>
    private int maxAnalyzedPathsForOneInput;

    private bool hasPayloads;

    private static readonly int PayloadSep = '\u001f';

    /// <summary>
    /// Whether position holes should appear in the automaton.
    /// </summary>
    private bool preservePositionIncrements;

    /// <summary>
    /// Number of entries the lookup was built with
    /// </summary>
    private long count = 0;

    /// <summary>
    /// Calls <see cref="AnalyzingSuggester(Directory, string, Analyzer, Analyzer, int, int, int, bool)">AnalyzingSuggester(analyzer, analyzer, EXACT_FIRST | PRESERVE_SEP, 256, -1, true)</see>
    /// </summary>
    public AnalyzingSuggester(Directory tempDir, string tempFileNamePrefix, Analyzer analyzer) : this(tempDir, tempFileNamePrefix, analyzer, analyzer, ExactFirst | PreserveSep, 256, -1, true)
    {
    }

    /// <summary>
    /// Calls <see cref="AnalyzingSuggester(Directory, string, Analyzer, Analyzer, int, int, int, bool)">AnalyzingSuggester(indexAnalyzer, queryAnalyzer, EXACT_FIRST | PRESERVE_SEP, 256, -1, true)</see>
    /// </summary>
    public AnalyzingSuggester(Directory tempDir, string tempFileNamePrefix, Analyzer indexAnalyzer, Analyzer queryAnalyzer) : this(tempDir, tempFileNamePrefix, indexAnalyzer, queryAnalyzer, ExactFirst | PreserveSep, 256, -1, true)
    {
    }

    /// <summary>
    /// Creates a new suggester.
    /// </summary>
    /// <param name="indexAnalyzer">Analyzer that will be used for analyzing suggestions while building the
    ///     index.</param>
    /// <param name="queryAnalyzer">Analyzer that will be used for analyzing query text during lookup</param>
    /// <param name="options">see <see cref="ExactFirst"/>, <see cref="PreserveSep"/></param>
    /// <param name="maxSurfaceFormsPerAnalyzedForm">Maximum number of surface forms to keep for a single
    ///     analyzed form. When there are too many surface forms we discard the lowest weighted ones.</param>
    /// <param name="maxGraphExpansions">Maximum number of graph paths to expand from the analyzed form. Set
    ///     this to -1 for no limit.</param>
    /// <param name="preservePositionIncrements">Whether position holes should appear in the automata</param>
    public AnalyzingSuggester(Directory tempDir, string tempFileNamePrefix, Analyzer indexAnalyzer, Analyzer queryAnalyzer, int options, int maxSurfaceFormsPerAnalyzedForm, int maxGraphExpansions, bool preservePositionIncrements)
    {
        this.indexAnalyzer = indexAnalyzer;
        this.queryAnalyzer = queryAnalyzer;
        if ((options & ~(ExactFirst | PreserveSep)) != 0)
        {
            throw new ArgumentException("options should only contain EXACT_FIRST and PRESERVE_SEP; got " + options);
        }

        this.exactFirst = (options & ExactFirst) != 0;
        this.preserveSep = (options & PreserveSep) != 0;

        // NOTE: this is just an implementation limitation; if
        // somehow this is a problem we could fix it by using
        // more than one byte to disambiguate ... but 256 seems
        // like it should be way more then enough.
        if (maxSurfaceFormsPerAnalyzedForm <= 0 || maxSurfaceFormsPerAnalyzedForm > 256)
        {
            throw new ArgumentException("maxSurfaceFormsPerAnalyzedForm must be > 0 and < 256 (got: " + maxSurfaceFormsPerAnalyzedForm + ")");
        }

        this.maxSurfaceFormsPerAnalyzedForm = maxSurfaceFormsPerAnalyzedForm;

        if (maxGraphExpansions < 1 && maxGraphExpansions != -1)
        {
            throw new ArgumentException("maxGraphExpansions must -1 (no limit) or > 0 (got: " + maxGraphExpansions + ")");
        }

        this.maxGraphExpansions = maxGraphExpansions;
        this.preservePositionIncrements = preservePositionIncrements;
        this.tempDir = tempDir;
        this.tempFileNamePrefix = tempFileNamePrefix;
    }

    /// <summary>
    /// Returns byte size of the underlying FST.
    /// </summary>
    public override long RamBytesUsed => fst == null ? 0 : fst.RamBytesUsed;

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

    // Replaces SEP with epsilon or remaps them if
    // we were asked to preserve them:
    private Automaton ReplaceSep(Automaton a)
    {
        int numStates = a.NumStates;
        Automaton.Builder result = new Automaton.Builder(numStates, a.NumTransitions);
        // Copy all states over
        result.CopyStates(a);

        // Go in reverse topo sort so we know we only have to
        // make one pass:
        Transition t = new Transition();
        int[] topoSortStates = Operations.TopoSortStates(a);
        for (int i = 0; i < topoSortStates.Length; i++)
        {
            int state = topoSortStates[topoSortStates.Length - 1 - i];
            int count = a.InitTransition(state, t);
            for (int j = 0; j < count; j++)
            {
                a.GetNextTransition(t);
                if (t.Min == TokenStreamToAutomaton.PosSep)
                {
                    if (Asserts.Enabled && !(t.Max == TokenStreamToAutomaton.PosSep))
                        throw new InvalidOperationException("t.Max==TokenStreamToAutomaton.PosSep");
                    if (preserveSep)
                    {
                        // Remap to SEP_LABEL:
                        result.AddTransition(state, t.Dest, SepLabel);
                    }
                    else
                    {
                        result.AddEpsilon(state, t.Dest);
                    }
                }
                else if (t.Min == TokenStreamToAutomaton.Hole)
                {
                    if (Asserts.Enabled && !(t.Max == TokenStreamToAutomaton.Hole))
                        throw new InvalidOperationException("t.Max==TokenStreamToAutomaton.Hole");

                    // Just remove the hole: there will then be two
                    // SEP tokens next to each other, which will only
                    // match another hole at search time.  Note that
                    // it will also match an empty-string token ... if
                    // that's somehow a problem we can always map HOLE
                    // to a dedicated byte (and escape it in the
                    // input).
                    result.AddEpsilon(state, t.Dest);
                }
                else
                {
                    result.AddTransition(state, t.Dest, t.Min, t.Max);
                }
            }
        }

        return result.Finish();
    }

    /// <summary>
    /// Used by subclass to change the lookup automaton, if necessary.
    /// </summary>
    protected internal virtual Automaton ConvertAutomaton(Automaton a)
    {
        return a;
    }

    internal virtual TokenStreamToAutomaton TokenStreamToAutomaton
    {
        get
        {
            TokenStreamToAutomaton tsta = new TokenStreamToAutomaton();
            tsta.SetPreservePositionIncrements(preservePositionIncrements);
            tsta.SetFinalOffsetGapAsHole(true);
            return tsta;
        }
    }

    private class AnalyzingComparator : IComparer<BytesRef>
    {
        private readonly bool hasPayloads;

        public AnalyzingComparator(bool hasPayloads)
        {
            this.hasPayloads = hasPayloads;
        }

        private readonly ByteArrayDataInput readerA = new ByteArrayDataInput();
        private readonly ByteArrayDataInput readerB = new ByteArrayDataInput();
        private readonly BytesRef scratchA = new BytesRef();
        private readonly BytesRef scratchB = new BytesRef();

        public virtual int Compare(BytesRef a, BytesRef b)
        {
            // First by analyzed form:
            readerA.Reset(a.Bytes, a.Offset, a.Length);
            scratchA.Length = readerA.ReadShort();
            scratchA.Bytes = a.Bytes;
            scratchA.Offset = readerA.Position;

            readerB.Reset(b.Bytes, b.Offset, b.Length);
            scratchB.Bytes = b.Bytes;
            scratchB.Length = readerB.ReadShort();
            scratchB.Offset = readerB.Position;

            int cmp = scratchA.CompareTo(scratchB);
            if (cmp != 0)
            {
                return cmp;
            }

            readerA.SkipBytes(scratchA.Length);
            readerB.SkipBytes(scratchB.Length);

            // Next by cost:
            long aCost = readerA.ReadInt();
            long bCost = readerB.ReadInt();
            if (Asserts.Enabled && !(DecodeWeight(aCost) >= 0))
                throw new InvalidOperationException("DecodeWeight(aCost)>=0");
            if (Asserts.Enabled && !(DecodeWeight(bCost) >= 0))
                throw new InvalidOperationException("DecodeWeight(bCost)>=0");
            if (aCost < bCost)
            {
                return -1;
            }
            else if (aCost > bCost)
            {
                return 1;
            }

            // Finally by surface form:
            if (hasPayloads)
            {
                scratchA.Length = readerA.ReadShort();
                scratchB.Length = readerB.ReadShort();
                scratchA.Offset = readerA.Position;
                scratchB.Offset = readerB.Position;
            }
            else
            {
                scratchA.Offset = readerA.Position;
                scratchB.Offset = readerB.Position;
                scratchA.Length = readerA.Length - readerA.Position;
                scratchB.Length = readerB.Length - readerB.Position;
            }

            if (Asserts.Enabled && !scratchA.IsValid())
                throw new InvalidOperationException("scratchA.IsValid()");
            if (Asserts.Enabled && !scratchB.IsValid())
                throw new InvalidOperationException("scratchB.IsValid()");

            return scratchA.CompareTo(scratchB);
        }
    }

    public override void Build(IInputIterator iterator)
    {
        if (iterator.HasContexts())
        {
            throw new ArgumentException("this suggester doesn't support contexts");
        }

        hasPayloads = iterator.HasPayloads();

        OfflineSorter sorter = new OfflineSorter(tempDir, tempFileNamePrefix, new AnalyzingComparator(hasPayloads));

        IndexOutput tempInput = tempDir.CreateTempOutput(tempFileNamePrefix, "input", IOContext.Default);

        OfflineSorter.ByteSequencesWriter writer = new OfflineSorter.ByteSequencesWriter(tempInput);
        OfflineSorter.ByteSequencesReader reader = null;
        BytesRefBuilder scratch = new BytesRefBuilder();

        TokenStreamToAutomaton ts2a = TokenStreamToAutomaton;

        string tempSortedFileName = null;

        long newCount = 0;
        byte[] buffer = new byte[8];
        try
        {
            ByteArrayDataOutput output = new ByteArrayDataOutput(buffer);

            for (BytesRef surfaceForm; (surfaceForm = iterator.Next()) != null;)
            {
                LimitedFiniteStringsIterator finiteStrings = new LimitedFiniteStringsIterator(ToAutomaton(surfaceForm, ts2a), maxGraphExpansions);

                for (IntsRef @string; (@string = finiteStrings.Next()) != null; newCount++)
                {
                    Lucene.Util.Fst.Util.ToBytesRef(@string, scratch);

                    // length of the analyzed text (FST input)
                    if (scratch.Length > short.MaxValue - 2)
                    {
                        throw new ArgumentException("cannot handle analyzed forms > " + (short.MaxValue - 2) + " in length (got " + scratch.Length + ")");
                    }

                    short analyzedLength = (short)scratch.Length;

                    // compute the required length:
                    // analyzed sequence + weight (4) + surface + analyzedLength (short)
                    int requiredLength = analyzedLength + 4 + surfaceForm.Length + 2;

                    BytesRef payload;

                    if (hasPayloads)
                    {
                        if (surfaceForm.Length > (short.MaxValue - 2))
                        {
                            throw new ArgumentException("cannot handle surface form > " + (short.MaxValue - 2) + " in length (got " + surfaceForm.Length + ")");
                        }

                        payload = iterator.Payload();
                        // payload + surfaceLength (short)
                        requiredLength += payload.Length + 2;
                    }
                    else
                    {
                        payload = null;
                    }

                    buffer = ArrayUtil.GrowNoCopy(buffer, requiredLength);

                    output.Reset(buffer);

                    output.WriteShort(analyzedLength);

                    output.WriteBytes(scratch.Bytes, 0, scratch.Length);

                    output.WriteInt(EncodeWeight(iterator.Weight()));

                    if (hasPayloads)
                    {
                        for (int i = 0; i < surfaceForm.Length; i++)
                        {
                            if (surfaceForm.Bytes[i] == PayloadSep)
                            {
                                throw new ArgumentException("surface form cannot contain unit separator character U+001F; this character is reserved");
                            }
                        }

                        output.WriteShort((short)surfaceForm.Length);
                        output.WriteBytes(surfaceForm.Bytes, surfaceForm.Offset, surfaceForm.Length);
                        output.WriteBytes(payload.Bytes, payload.Offset, payload.Length);
                    }
                    else
                    {
                        output.WriteBytes(surfaceForm.Bytes, surfaceForm.Offset, surfaceForm.Length);
                    }

                    if (Asserts.Enabled && !(output.Position == requiredLength))
                        throw new InvalidOperationException(output.Position + " vs " + requiredLength);
                    writer.Write(buffer, 0, output.Position);
                }

                maxAnalyzedPathsForOneInput = Math.Max(maxAnalyzedPathsForOneInput, finiteStrings.Count);
            }

            CodecUtil.WriteFooter(tempInput);
            writer.Dispose();

            // Sort all input/output pairs (required by FST.Builder):
            tempSortedFileName = sorter.Sort(tempInput.Name);

            // Free disk space:
            tempDir.DeleteFile(tempInput.Name);

            reader = new OfflineSorter.ByteSequencesReader(tempDir.OpenChecksumInput(tempSortedFileName), tempSortedFileName);

            PairOutputs<Long, BytesRef> outputs = new PairOutputs<Long, BytesRef>(PositiveIntOutputs.Singleton, ByteSequenceOutputs.Singleton);
            FSTCompiler<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fstCompiler = new FSTCompiler.Builder<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>(FST.InputType.Byte1, outputs).Build();

            // Build FST:
            BytesRefBuilder previousAnalyzed = null;
            BytesRefBuilder analyzed = new BytesRefBuilder();
            BytesRef surface = new BytesRef();
            IntsRefBuilder scratchInts = new IntsRefBuilder();
            ByteArrayDataInput input = new ByteArrayDataInput();

            // Used to remove duplicate surface forms (but we
            // still index the highest-weight one).  We clear
            // this when we see a new analyzed form, so it cannot
            // grow unbounded (at most 256 entries):
            HashSet<BytesRef> seenSurfaceForms = new HashSet<BytesRef>();

            int dedup = 0;
            while (true)
            {
                BytesRef bytes = reader.Next();
                if (bytes == null)
                {
                    break;
                }

                input.Reset(bytes.Bytes, bytes.Offset, bytes.Length);
                short analyzedLength = input.ReadShort();
                analyzed.GrowNoCopy(analyzedLength + 2);
                input.ReadBytes(analyzed.Bytes, 0, analyzedLength);
                analyzed.Length = analyzedLength;

                long cost = input.ReadInt();

                surface.Bytes = bytes.Bytes;
                if (hasPayloads)
                {
                    surface.Length = input.ReadShort();
                    surface.Offset = input.Position;
                }
                else
                {
                    surface.Offset = input.Position;
                    surface.Length = bytes.Length - surface.Offset;
                }

                if (previousAnalyzed == null)
                {
                    previousAnalyzed = new BytesRefBuilder();
                    previousAnalyzed.CopyBytes(analyzed.Get());
                    seenSurfaceForms.Add(BytesRef.DeepCopyOf(surface));
                }
                else if (analyzed.Get().Equals(previousAnalyzed.Get()))
                {
                    dedup++;
                    if (dedup >= maxSurfaceFormsPerAnalyzedForm)
                    {
                        // More than maxSurfaceFormsPerAnalyzedForm
                        // dups: skip the rest:
                        continue;
                    }

                    if (seenSurfaceForms.Contains(surface))
                    {
                        continue;
                    }

                    seenSurfaceForms.Add(BytesRef.DeepCopyOf(surface));
                }
                else
                {
                    dedup = 0;
                    previousAnalyzed.CopyBytes(analyzed);
                    seenSurfaceForms.Clear();
                    seenSurfaceForms.Add(BytesRef.DeepCopyOf(surface));
                }

                // TODO: I think we can avoid the extra 2 bytes when
                // there is no dup (dedup==0), but we'd have to fix
                // the exactFirst logic ... which would be sort of
                // hairy because we'd need to special case the two
                // (dup/not dup)...

                // NOTE: must be byte 0 so we sort before whatever
                // is next
                analyzed.Append((byte)0);
                analyzed.Append((byte)dedup);

                Lucene.Util.Fst.Util.ToIntsRef(analyzed.Get(), scratchInts);
                // System.out.println("ADD: " + scratchInts + " -> " + cost + ": " +
                // surface.utf8ToString());
                if (!hasPayloads)
                {
                    fstCompiler.Add(scratchInts.Get(), outputs.NewPair(cost, BytesRef.DeepCopyOf(surface)));
                }
                else
                {
                    int payloadOffset = input.Position + surface.Length;
                    int payloadLength = bytes.Length - payloadOffset;
                    BytesRef br = new BytesRef(surface.Length + 1 + payloadLength);
                    Array.Copy(surface.Bytes, surface.Offset, br.Bytes, 0, surface.Length);
                    br.Bytes[surface.Length] = (byte)PayloadSep;
                    Array.Copy(bytes.Bytes, payloadOffset, br.Bytes, surface.Length + 1, payloadLength);
                    br.Length = br.Bytes.Length;
                    fstCompiler.Add(scratchInts.Get(), outputs.NewPair(cost, br));
                }
            }

            fst = Lucene.Util.Fst.FST.FromFSTReader(fstCompiler.Compile(), fstCompiler.FSTReader);
            Volatile.Write(ref count, newCount);

            // Util.dotToFile(fst, "/tmp/suggest.dot");
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(reader, writer);
            IOUtils.DeleteFilesIgnoringExceptions(tempDir, tempInput.Name, tempSortedFileName);
        }
    }

    public override bool Store(DataOutput output)
    {
        output.WriteVLong(Volatile.Read(ref count));
        if (fst == null)
        {
            return false;
        }

        fst.Save(output, output);
        output.WriteVInt(maxAnalyzedPathsForOneInput);
        output.WriteByte((byte)(hasPayloads ? 1 : 0));
        return true;
    }

    public override bool Load(DataInput input)
    {
        Volatile.Write(ref count, input.ReadVLong());
        PairOutputs<Long, BytesRef> outputs = new PairOutputs<Long, BytesRef>(PositiveIntOutputs.Singleton, ByteSequenceOutputs.Singleton);
        this.fst = new FST<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>(Lucene.Util.Fst.FST.ReadMetadata(input, outputs), input);
        maxAnalyzedPathsForOneInput = input.ReadVInt();
        hasPayloads = input.ReadByte() == 1;
        return true;
    }

    private LookupResult GetLookupResult(long output1, BytesRef output2, CharsRefBuilder spare)
    {
        LookupResult result;
        if (hasPayloads)
        {
            int sepIndex = -1;
            for (int i = 0; i < output2.Length; i++)
            {
                if (output2.Bytes[output2.Offset + i] == PayloadSep)
                {
                    sepIndex = i;
                    break;
                }
            }

            if (Asserts.Enabled && !(sepIndex != -1))
                throw new InvalidOperationException("sepIndex!=-1");
            spare.Grow(sepIndex);
            int payloadLen = output2.Length - sepIndex - 1;
            spare.CopyUTF8Bytes(output2.Bytes, output2.Offset, sepIndex);
            BytesRef payload = new BytesRef(payloadLen);
            Array.Copy(output2.Bytes, sepIndex + 1, payload.Bytes, 0, payloadLen);
            payload.Length = payloadLen;
            result = new LookupResult(spare.ToString(), DecodeWeight(output1), payload);
        }
        else
        {
            spare.Grow(output2.Length);
            spare.CopyUTF8Bytes(output2);
            result = new LookupResult(spare.ToString(), DecodeWeight(output1));
        }

        return result;
    }

    private bool SameSurfaceForm(BytesRef key, BytesRef output2)
    {
        if (hasPayloads)
        {
            // output2 has at least PAYLOAD_SEP byte:
            if (key.Length >= output2.Length)
            {
                return false;
            }

            for (int i = 0; i < key.Length; i++)
            {
                if (key.Bytes[key.Offset + i] != output2.Bytes[output2.Offset + i])
                {
                    return false;
                }
            }

            return output2.Bytes[output2.Offset + key.Length] == PayloadSep;
        }
        else
        {
            return key.BytesEquals(output2);
        }
    }

    public override IList<LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, bool onlyMorePopular, int num)
    {
        if (Asserts.Enabled && !(num > 0))
            throw new InvalidOperationException("num>0");

        if (onlyMorePopular)
        {
            throw new ArgumentException("this suggester only works with onlyMorePopular=false");
        }

        if (contexts != null)
        {
            throw new ArgumentException("this suggester doesn't support contexts");
        }

        if (fst == null)
        {
            return Collections.EmptyList<LookupResult>();
        }

        // System.out.println("lookup key=" + key + " num=" + num);
        for (int i = 0; i < key.Length; i++)
        {
            if (key.CharAt(i) == 0x1E)
            {
                throw new ArgumentException("lookup key cannot contain HOLE character U+001E; this character is reserved");
            }

            if (key.CharAt(i) == 0x1F)
            {
                throw new ArgumentException("lookup key cannot contain unit separator character U+001F; this character is reserved");
            }
        }

        BytesRef utf8Key = new BytesRef(key);
        try
        {
            Automaton lookupAutomaton = ToLookupAutomaton(key);
            CharsRefBuilder spare = new CharsRefBuilder();

            // System.out.println("  now intersect exactFirst=" + exactFirst);

            // Intersect automaton w/ suggest wFST and get all
            // prefix starting nodes & their outputs:
            // final PathIntersector intersector = getPathIntersector(lookupAutomaton, fst);

            // System.out.println("  prefixPaths: " + prefixPaths.size());
            BytesReader bytesReader = fst.GetBytesReader();

            FST.Arc<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> scratchArc = new FST.Arc<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>();
            IList<LookupResult> results = new List<LookupResult>();

            IList<FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>> prefixPaths = FSTUtil.IntersectPrefixPaths(ConvertAutomaton(lookupAutomaton), fst);

            if (exactFirst)
            {
                int count = 0;
                foreach (FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> path in prefixPaths)
                {
                    if (fst.FindTargetArc(EndByte, path.FstNode, scratchArc, bytesReader) != null)
                    {
                        // This node has END_BYTE arc leaving, meaning it's an
                        // "exact" match:
                        count++;
                    }
                }

                // Searcher just to find the single exact only
                // match, if present:
                Lucene.Util.Fst.Util.TopNSearcher<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> exactSearcher;
                exactSearcher = new Lucene.Util.Fst.Util.TopNSearcher<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>(fst, count * maxSurfaceFormsPerAnalyzedForm, count * maxSurfaceFormsPerAnalyzedForm, weightComparator);

                // NOTE: we could almost get away with only using
                // the first start node.  The only catch is if
                // maxSurfaceFormsPerAnalyzedForm had kicked in and
                // pruned our exact match from one of these nodes
                // ...:
                foreach (FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> path in prefixPaths)
                {
                    if (fst.FindTargetArc(EndByte, path.FstNode, scratchArc, bytesReader) != null)
                    {
                        // This node has END_BYTE arc leaving, meaning it's an
                        // "exact" match:
                        exactSearcher.AddStartPaths(scratchArc, fst.Outputs.Add(path.Output, scratchArc.Output), false, path.Input);
                    }
                }

                Lucene.Util.Fst.Util.TopResults<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> exactCompletions = exactSearcher.Search();
                if (Asserts.Enabled && !exactCompletions.IsComplete)
                    throw new InvalidOperationException("exactCompletions.IsComplete");

                // NOTE: this is rather inefficient: we enumerate
                // every matching "exactly the same analyzed form"
                // path, and then do linear scan to see if one of
                // these exactly matches the input.  It should be
                // possible (though hairy) to do something similar
                // to getByOutput, since the surface form is encoded
                // into the FST output, so we more efficiently hone
                // in on the exact surface-form match.  Still, I
                // suspect very little time is spent in this linear
                // search: it's bounded by how many prefix start
                // nodes we have and the
                // maxSurfaceFormsPerAnalyzedForm:
                foreach (Lucene.Util.Fst.Util.Result<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> completion in exactCompletions)
                {
                    BytesRef output2 = completion.Output.Output2;
                    if (SameSurfaceForm(utf8Key, output2))
                    {
                        results.Add(GetLookupResult(completion.Output.Output1, output2, spare));
                        break;
                    }
                }

                if (results.Count == num)
                {
                    // That was quick:
                    return results;
                }
            }

            Lucene.Util.Fst.Util.TopNSearcher<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> searcher;
            searcher = new AnonymousTopNSearcher(this, utf8Key, results, num);

            prefixPaths = GetFullPrefixPaths(prefixPaths, lookupAutomaton, fst);

            foreach (FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> path in prefixPaths)
            {
                searcher.AddStartPaths(path.FstNode, path.Output, true, path.Input);
            }

            Lucene.Util.Fst.Util.TopResults<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> completions = searcher.Search();
            if (Asserts.Enabled && !completions.IsComplete)
                throw new InvalidOperationException("completions.IsComplete");

            foreach (Lucene.Util.Fst.Util.Result<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> completion in completions)
            {
                LookupResult result = GetLookupResult(completion.Output.Output1, completion.Output.Output2, spare);

                // TODO: for fuzzy case would be nice to return
                // how many edits were required

                // System.out.println("    result=" + result);
                results.Add(result);

                if (results.Count == num)
                {
                    // In the exactFirst=true case the search may
                    // produce one extra path
                    break;
                }
            }

            return results;
        }
        catch (IOException bogus)
        {
            throw new Exception(bogus.Message, bogus);
        }
    }

    private sealed class AnonymousTopNSearcher(AnalyzingSuggester pclass, BytesRef utf8Key, IList<LookupResult> results, int num) : Lucene.Util.Fst.Util.TopNSearcher<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>(pclass.fst, num - results.Count, num * pclass.maxAnalyzedPathsForOneInput, weightComparator)
    {
        private readonly HashSet<BytesRef> seen = new HashSet<BytesRef>();

        protected override bool AcceptResult(IntsRef input, PairOutputs<Long, BytesRef>.Pair<Long, BytesRef> output)
        {
            // Dedup: when the input analyzes to a graph we
            // can get duplicate surface forms:
            if (seen.Contains(output.Output2))
            {
                return false;
            }

            seen.Add(output.Output2);

            if (!pclass.exactFirst)
            {
                return true;
            }
            else
            {
                // In exactFirst mode, don't accept any paths
                // matching the surface form since that will
                // create duplicate results:
                if (pclass.SameSurfaceForm(utf8Key, output.Output2))
                {
                    // We found exact match, which means we should
                    // have already found it in the first search:
                    if (Asserts.Enabled && !(results.Count == 1))
                        throw new InvalidOperationException("results.Count==1");
                    return false;
                }
                else
                {
                    return true;
                }
            }
        }
    }

    public override long Count => Volatile.Read(ref count);

    /// <summary>
    /// Returns all prefix paths to initialize the search.
    /// </summary>
    protected virtual IList<FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>> GetFullPrefixPaths(IList<FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>> prefixPaths, Automaton lookupAutomaton, FST<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fst)
    {
        return prefixPaths;
    }

    internal Automaton ToAutomaton(BytesRef surfaceForm, TokenStreamToAutomaton ts2a)
    {
        // Analyze surface form:
        Automaton automaton;
        using (TokenStream ts = indexAnalyzer.GetTokenStream("", surfaceForm.Utf8ToString()))
        {
            // Create corresponding automaton: labels are bytes
            // from each analyzed token, with byte 0 used as
            // separator between tokens:
            automaton = ts2a.ToAutomaton(ts);
        }

        automaton = ReplaceSep(automaton);
        automaton = ConvertAutomaton(automaton);

        // Get all paths from the automaton (there can be
        // more than one path, eg if the analyzer created a
        // graph using SynFilter or WDF):
        return automaton;
    }

    internal Automaton ToLookupAutomaton(string key)
    {
        // TODO: is there a Reader from a CharSequence?
        // Turn tokenstream into automaton:
        Automaton automaton = null;
        using (TokenStream ts = queryAnalyzer.GetTokenStream("", key.ToString()))
        {
            automaton = TokenStreamToAutomaton.ToAutomaton(ts);
        }

        automaton = ReplaceSep(automaton);

        // TODO: we can optimize this somewhat by determinizing
        // while we convert
        automaton = Operations.Determinize(automaton, DefaultDeterminizeWorkLimit);
        return automaton;
    }

    /// <summary>
    /// Returns the weight associated with an input string, or null if it does not exist.
    /// </summary>
    public virtual object Get(string key)
    {
        throw new NotSupportedException();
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

    internal static readonly IComparer<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> weightComparator = new AnonymousComparator();

    private sealed class AnonymousComparator() : IComparer<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>
    {
        public int Compare(PairOutputs<Long, BytesRef>.Pair<Long, BytesRef> left, PairOutputs<Long, BytesRef>.Pair<Long, BytesRef> right)
        {
            return left.Output1.CompareTo(right.Output1);
        }
    }
}
