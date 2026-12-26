using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;
using Lucene.Util.Automaton;
using Lucene.Util.Fst;
using static Lucene.Util.Automaton.Operations;

namespace Lucene.Search.Suggest.Analyzing;

/// <summary>
/// <para>
/// Implements a fuzzy <see cref="AnalyzingSuggester"/>. The similarity measurement is based on the
/// Damerau-Levenshtein (optimal string alignment) algorithm, though you can explicitly choose
/// classic Levenshtein by passing <c>false</c> for the <c>transpositions</c> parameter.
/// </para>
/// <para>
/// At most, this query will match terms up to <see cref="Lucene.Util.Automaton.LevenshteinAutomata.MaximumSupportedDistance"/> edits. Higher
/// distances are not supported. Note that the fuzzy distance is measured in "byte space" on the
/// bytes returned by the <see cref="TokenStream"/>'s <see cref="ITermToBytesRefAttribute"/>, usually UTF8. By
/// default the analyzed bytes must be at least 3 <see cref="DefaultMinFuzzyLength"/> bytes before any
/// edits are considered. Furthermore, the first 1 <see cref="DefaultNonFuzzyPrefix"/> byte is not
/// allowed to be edited. We allow up to 1 (@link #DEFAULT_MAX_EDITS} edit. If <see cref="unicodeAware"/>
/// parameter in the constructor is set to true, maxEdits, minFuzzyLength, transpositions and
/// nonFuzzyPrefix are measured in Unicode code points (actual letters) instead of bytes.
/// </para>
/// <para>
/// NOTE: This suggester does not boost suggestions that required no edits over suggestions that
/// did require edits. This is a known limitation.
/// </para>
/// <para>
/// Note: complex query analyzers can have a significant impact on the lookup performance. It's
/// recommended to not use analyzers that drop or inject terms like synonyms to keep the complexity
/// of the prefix intersection low for good lookup performance. At index time, complex analyzers can
/// safely be used.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class FuzzySuggester : AnalyzingSuggester
{
    private readonly int maxEdits;
    private readonly bool transpositions;
    private readonly int nonFuzzyPrefix;
    private readonly int minFuzzyLength;
    private readonly bool unicodeAware;

    /// <summary>
    /// Measure maxEdits, minFuzzyLength, transpositions and nonFuzzyPrefix parameters in Unicode code
    /// points (actual letters) instead of bytes.
    /// </summary>
    public static readonly bool DefaultUnicodeAware = false;

    /// <summary>
    /// The default minimum length of the key passed to <see cref="Lookup"/> before any edits are allowed.
    /// </summary>
    public static readonly int DefaultMinFuzzyLength = 3;

    /// <summary>
    /// The default prefix length where edits are not allowed.
    /// </summary>
    public static readonly int DefaultNonFuzzyPrefix = 1;

    /// <summary>
    /// The default maximum number of edits for fuzzy suggestions.
    /// </summary>
    public static readonly int DefaultMaxEdits = 1;

    /// <summary>
    /// The default transposition value passed to <see cref="LevenshteinAutomata"/>
    /// </summary>
    public static readonly bool DefaultTranspositions = true;

    /// <summary>
    /// Creates a <see cref="FuzzySuggester"/> instance initialized with default values.
    /// </summary>
    /// <param name="analyzer">the analyzer used for this suggester</param>
    public FuzzySuggester(Directory tempDir, string tempFileNamePrefix, Analyzer analyzer) : this(tempDir, tempFileNamePrefix, analyzer, analyzer)
    {
    }

    /// <summary>
    /// Creates a <see cref="FuzzySuggester"/> instance with an index and query analyzer initialized with
    /// default values.
    /// </summary>
    /// <param name="indexAnalyzer">Analyzer that will be used for analyzing suggestions while building the
    ///     index.</param>
    /// <param name="queryAnalyzer">Analyzer that will be used for analyzing query text during lookup</param>
    public FuzzySuggester(Directory tempDir, string tempFileNamePrefix, Analyzer indexAnalyzer, Analyzer queryAnalyzer) : this(tempDir, tempFileNamePrefix, indexAnalyzer, queryAnalyzer, ExactFirst | PreserveSep, 256, -1, true, DefaultMaxEdits, DefaultTranspositions, DefaultNonFuzzyPrefix, DefaultMinFuzzyLength, DefaultUnicodeAware)
    {
    }

    /// <summary>
    /// Creates a <see cref="FuzzySuggester"/> instance.
    /// </summary>
    /// <param name="indexAnalyzer">Analyzer that will be used for analyzing suggestions while building the
    ///     index.</param>
    /// <param name="queryAnalyzer">Analyzer that will be used for analyzing query text during lookup</param>
    /// <param name="options">see <see cref="AnalyzingSuggester.ExactFirst"/>, <see cref="AnalyzingSuggester.PreserveSep"/></param>
    /// <param name="maxSurfaceFormsPerAnalyzedForm">Maximum number of surface forms to keep for a single
    ///     analyzed form. When there are too many surface forms we discard the lowest weighted ones.</param>
    /// <param name="maxGraphExpansions">Maximum number of graph paths to expand from the analyzed form. Set
    ///     this to -1 for no limit.</param>
    /// <param name="preservePositionIncrements">Whether position holes should appear in the automaton</param>
    /// <param name="maxEdits">must be &gt;= 0 and &lt;= <see cref="LevenshteinAutomata.MaximumSupportedDistance"/> .</param>
    /// <param name="transpositions"><c>true</c> if transpositions should be treated as a primitive edit
    ///     operation. If this is false, comparisons will implement the classic Levenshtein algorithm.</param>
    /// <param name="nonFuzzyPrefix">length of common (non-fuzzy) prefix (see default <see cref="DefaultNonFuzzyPrefix"/></param>
    /// <param name="minFuzzyLength">minimum length of lookup key before any edits are allowed (see default
    ///     <see cref="DefaultMinFuzzyLength"/>)</param>
    /// <param name="unicodeAware">operate Unicode code points instead of bytes.</param>
    public FuzzySuggester(Directory tempDir, string tempFileNamePrefix, Analyzer indexAnalyzer, Analyzer queryAnalyzer, int options, int maxSurfaceFormsPerAnalyzedForm, int maxGraphExpansions, bool preservePositionIncrements, int maxEdits, bool transpositions, int nonFuzzyPrefix, int minFuzzyLength, bool unicodeAware) : base(tempDir, tempFileNamePrefix, indexAnalyzer, queryAnalyzer, options, maxSurfaceFormsPerAnalyzedForm, maxGraphExpansions, preservePositionIncrements)
    {
        if (maxEdits < 0 || maxEdits > LevenshteinAutomata.MaximumSupportedDistance)
        {
            throw new ArgumentException("maxEdits must be between 0 and " + LevenshteinAutomata.MaximumSupportedDistance);
        }

        if (nonFuzzyPrefix < 0)
        {
            throw new ArgumentException("nonFuzzyPrefix must not be >= 0 (got " + nonFuzzyPrefix + ")");
        }

        if (minFuzzyLength < 0)
        {
            throw new ArgumentException("minFuzzyLength must not be >= 0 (got " + minFuzzyLength + ")");
        }

        this.maxEdits = maxEdits;
        this.transpositions = transpositions;
        this.nonFuzzyPrefix = nonFuzzyPrefix;
        this.minFuzzyLength = minFuzzyLength;
        this.unicodeAware = unicodeAware;
    }

    protected override IList<FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>> GetFullPrefixPaths(IList<FSTUtil.Path<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>>> prefixPaths, Automaton lookupAutomaton, FST<PairOutputs<Long, BytesRef>.Pair<Long, BytesRef>> fst)
    {
        // TODO: right now there's no penalty for fuzzy/edits,
        // ie a completion whose prefix matched exactly what the
        // user typed gets no boost over completions that
        // required an edit, which get no boost over completions
        // requiring two edits.  I suspect a multiplicative
        // factor is appropriate (eg, say a fuzzy match must be at
        // least 2X better weight than the non-fuzzy match to
        // "compete") ... in which case I think the wFST needs
        // to be log weights or something ...
        Automaton levA = ConvertAutomaton(ToLevenshteinAutomata(lookupAutomaton));
        /*
        Writer w = new OutputStreamWriter(new FileOutputStream("out.dot"), StandardCharsets.UTF_8);
        w.write(levA.toDot());
        w.close();
        System.out.println("Wrote LevA to out.dot");
        */
        return FSTUtil.IntersectPrefixPaths(levA, fst);
    }

    protected internal override Automaton ConvertAutomaton(Automaton a)
    {
        if (unicodeAware)
        {
            Automaton utf8automaton = new UTF32ToUTF8().Convert(a);
            utf8automaton = Operations.Determinize(utf8automaton, DefaultDeterminizeWorkLimit);
            return utf8automaton;
        }
        else
        {
            return a;
        }
    }

    internal override TokenStreamToAutomaton TokenStreamToAutomaton
    {
        get
        {
            TokenStreamToAutomaton tsta = base.TokenStreamToAutomaton;
            tsta.SetUnicodeArcs(unicodeAware);
            return tsta;
        }
    }

    internal Automaton ToLevenshteinAutomata(Automaton automaton)
    {
        IList<Automaton> subs = new List<Automaton>();
        FiniteStringsIterator finiteStrings = new FiniteStringsIterator(automaton);
        for (IntsRef @string; (@string = finiteStrings.Next()) != null;)
        {
            if (@string.Length <= nonFuzzyPrefix || @string.Length < minFuzzyLength)
            {
                subs.Add(Automata.MakeString(@string.Ints, @string.Offset, @string.Length));
            }
            else
            {
                int[] ints = new int[@string.Length - nonFuzzyPrefix];
                Array.Copy(@string.Ints, @string.Offset + nonFuzzyPrefix, ints, 0, ints.Length);
                // TODO: maybe add alphaMin to LevenshteinAutomata,
                // and pass 1 instead of 0?  We probably don't want
                // to allow the trailing dedup bytes to be
                // edited... but then 0 byte is "in general" allowed
                // on input (but not in UTF8).
                LevenshteinAutomata lev = new LevenshteinAutomata(ints, unicodeAware ? Character.MaxCodePoint : 255, transpositions);
                subs.Add(lev.ToAutomaton(maxEdits, UnicodeUtil.NewString(@string.Ints, @string.Offset, nonFuzzyPrefix)));
            }
        }

        if (subs.IsEmpty())
        {
            // automaton is empty, there is no accepted paths through it
            return Automata.MakeEmpty(); // matches nothing
        }
        else if (subs.Count == 1)
        {
            // no synonyms or anything: just a single path through the tokenstream
            return subs[0];
        }
        else
        {
            // multiple paths: this is really scary! is it slow?
            // maybe we should not do this and throw UOE?
            Automaton a = Operations.Union(subs);
            // TODO: we could call toLevenshteinAutomata() before det?
            // this only happens if you have multiple paths anyway (e.g. synonyms)
            return Operations.Determinize(a, DefaultDeterminizeWorkLimit);
        }
    }
}
