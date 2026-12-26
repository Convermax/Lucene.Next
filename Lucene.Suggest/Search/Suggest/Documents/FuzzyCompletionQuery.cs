using System.Text;
using Lucene.Analysis;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// A <see cref="CompletionQuery"/> that match documents containing terms within an edit distance of the
/// specified prefix.
/// </para>
/// <para>
/// This query boost documents relative to how similar the indexed terms are to the provided
/// prefix.
/// </para>
/// <para>
/// Example usage of querying an analyzed prefix within an edit distance of 1 of 'subg' against a
/// field 'suggest_field' is as follows:
/// </para>
/// <code>
///  CompletionQuery query = new FuzzyCompletionQuery(analyzer, new Term("suggest_field", "subg"));
/// </code>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FuzzyCompletionQuery : PrefixCompletionQuery
{
    /// <summary>
    /// Measure maxEdits, minFuzzyLength, transpositions and nonFuzzyPrefix parameters in Unicode code
    /// points (actual letters) instead of bytes.
    /// </summary>
    public static readonly bool DefaultUnicodeAware = false;

    /// <summary>
    /// The default minimum length of the key before any edits are allowed.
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

    private readonly int maxEdits;
    private readonly bool transpositions;
    private readonly int nonFuzzyPrefix;
    private readonly int minFuzzyLength;
    private readonly bool unicodeAware;
    private readonly int determinizeWorkLimit;

    /// <summary>
    /// Calls <see cref="FuzzyCompletionQuery.FuzzyCompletionQuery(Analyzer, Term, BitsProducer)"/> with no
    /// filter
    /// </summary>
    public FuzzyCompletionQuery(Analyzer analyzer, Term term) : this(analyzer, term, null)
    {
    }

    /// <summary>
    /// Calls <see cref="FuzzyCompletionQuery.FuzzyCompletionQuery(Analyzer, Term, BitsProducer, int, bool, int, int, bool, int)"/> with defaults for <c>maxEdits</c>, <c>transpositions</c>, <c>nonFuzzyPrefix</c>, <c>minFuzzyLength</c>, <c>unicodeAware</c>
    /// and <c>determinizeWorkLimit</c> See <see cref="DefaultMaxEdits"/>, <see cref="DefaultTranspositions"/>, <see cref="DefaultNonFuzzyPrefix"/>, <see cref="DefaultMinFuzzyLength"/>,
    /// <see cref="DefaultUnicodeAware"/> and <see cref="Operations.DefaultDeterminizeWorkLimit"/> for
    /// defaults
    /// </summary>
    public FuzzyCompletionQuery(Analyzer analyzer, Term term, BitsProducer filter) : this(analyzer, term, filter, DefaultMaxEdits, DefaultTranspositions, DefaultNonFuzzyPrefix, DefaultMinFuzzyLength, DefaultUnicodeAware, Operations.DefaultDeterminizeWorkLimit)
    {
    }

    /// <summary>
    /// Constructs an analyzed fuzzy prefix completion query
    /// </summary>
    /// <param name="analyzer">used to analyze the provided <see cref="Term.Text"/></param>
    /// <param name="term">query is run against <see cref="Term.Field"/> and <see cref="Term.Text"/> is analyzed with
    ///     <c>analyzer</c></param>
    /// <param name="filter">used to query on a sub set of documents</param>
    /// <param name="maxEdits">maximum number of acceptable edits</param>
    /// <param name="transpositions">value passed to <see cref="LevenshteinAutomata"/></param>
    /// <param name="nonFuzzyPrefix">prefix length where edits are not allowed</param>
    /// <param name="minFuzzyLength">minimum prefix length before any edits are allowed</param>
    /// <param name="unicodeAware">treat prefix as unicode rather than bytes</param>
    /// <param name="determinizeWorkLimit">maximum effort allowed to determinize the <see cref="LevenshteinAutomata"/></param>
    public FuzzyCompletionQuery(Analyzer analyzer, Term term, BitsProducer filter, int maxEdits, bool transpositions, int nonFuzzyPrefix, int minFuzzyLength, bool unicodeAware, int determinizeWorkLimit) : base(analyzer, term, filter)
    {
        this.maxEdits = maxEdits;
        this.transpositions = transpositions;
        this.nonFuzzyPrefix = nonFuzzyPrefix;
        this.minFuzzyLength = minFuzzyLength;
        this.unicodeAware = unicodeAware;
        this.determinizeWorkLimit = determinizeWorkLimit;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Automaton originalAutomata;
        using (CompletionTokenStream stream = (CompletionTokenStream)analyzer.GetTokenStream(Field, Term.Text))
        {
            originalAutomata = stream.ToAutomaton(unicodeAware);
        }

        HashSet<IntsRef> refs = new HashSet<IntsRef>();
        Automaton automaton = ToLevenshteinAutomata(originalAutomata, refs);
        if (unicodeAware)
        {
            Automaton utf8automaton = new UTF32ToUTF8().Convert(automaton);
            utf8automaton = Operations.Determinize(utf8automaton, determinizeWorkLimit);
            automaton = utf8automaton;
        }
        // TODO Accumulating all refs is bad, because the resulting set may be very big.
        // TODO Better iterate over automaton again inside FuzzyCompletionWeight?
        return new FuzzyCompletionWeight(this, automaton, refs);
    }

    private Automaton ToLevenshteinAutomata(Automaton automaton, HashSet<IntsRef> refs)
    {
        IList<Automaton> subs = new List<Automaton>();
        FiniteStringsIterator finiteStrings = new FiniteStringsIterator(automaton);
        for (IntsRef @string; (@string = finiteStrings.Next()) != null;)
        {
            refs.Add(IntsRef.DeepCopyOf(@string));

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
            return Operations.Determinize(a, determinizeWorkLimit);
        }
    }

    /// <summary>
    /// Get the maximum edit distance for fuzzy matches
    /// </summary>
    public virtual int MaxEdits => maxEdits;

    /// <summary>
    /// Return whether transpositions count as a single edit
    /// </summary>
    public virtual bool IsTranspositions => transpositions;

    /// <summary>
    /// Get the length of a prefix where no edits are permitted
    /// </summary>
    public virtual int NonFuzzyPrefix => nonFuzzyPrefix;

    /// <summary>
    /// Get the minimum length of a term considered for matching
    /// </summary>
    public virtual int MinFuzzyLength => minFuzzyLength;

    /// <summary>
    /// Return true if lengths are measured in unicode code-points rather than bytes
    /// </summary>
    public virtual bool IsUnicodeAware => unicodeAware;

    /// <summary>
    /// Get the maximum effort to use determinizing
    /// </summary>
    public virtual int DeterminizeWorkLimit => determinizeWorkLimit;

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        if (!Field.Equals(field))
        {
            buffer.Append(Field);
            buffer.Append(":");
        }

        buffer.Append(Term.Text);
        buffer.Append('*');
        buffer.Append('~');
        buffer.Append(JavaText.Format(maxEdits));
        if (Filter != null)
        {
            buffer.Append(",");
            buffer.Append("filter");
            buffer.Append(Filter.ToString());
        }

        return buffer.ToString();
    }

    private class FuzzyCompletionWeight : CompletionWeight
    {
        private readonly HashSet<IntsRef> refs;
        internal int currentBoost = 0;

        public FuzzyCompletionWeight(CompletionQuery query, Automaton automaton, HashSet<IntsRef> refs) : base(query, automaton)
        {
            this.refs = refs;
        }

        protected internal override void SetNextMatch(IntsRef pathPrefix)
        {
            // NOTE: the last letter of the matched prefix for the exact
            // match never makes it through here
            // so an exact match and a match with only a edit at the
            // end is boosted the same
            int maxCount = 0;
            foreach (IntsRef @ref in refs)
            {
                int minLength = Math.Min(@ref.Length, pathPrefix.Length);
                int count = 0;
                for (int i = 0; i < minLength; i++)
                {
                    if (@ref.Ints[i + @ref.Offset] == pathPrefix.Ints[i + pathPrefix.Offset])
                    {
                        count++;
                    }
                    else
                    {
                        break;
                    }
                }

                maxCount = Math.Max(maxCount, count);
            }

            currentBoost = maxCount;
        }

        protected internal override float Boost()
        {
            return currentBoost;
        }
    }
}
