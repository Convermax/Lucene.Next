using System.Text;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search.Similarities;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A Query that matches documents containing a particular sequence of terms. A PhraseQuery is built
/// by QueryParser for input like <c>"new york"</c>.
/// </para>
/// <para>
/// This query may be combined with other terms or queries with a <see cref="BooleanQuery"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: All terms in the phrase must match, even those at the same position. If you have
/// terms at the same position, perhaps synonyms, you probably want <see cref="MultiPhraseQuery"/> instead
/// which only requires one term at a position to match. <br/>
/// Also, Leading holes don't have any particular meaning for this query and will be ignored. For
/// instance this query:
/// </para>
/// <code>
/// PhraseQuery.Builder builder = new PhraseQuery.Builder();
/// builder.add(new Term("body", "one"), 4);
/// builder.add(new Term("body", "two"), 5);
/// PhraseQuery pq = builder.build();
/// </code>
/// <para>
/// is equivalent to the below query:
/// </para>
/// <code>
/// PhraseQuery.Builder builder = new PhraseQuery.Builder();
/// builder.add(new Term("body", "one"), 0);
/// builder.add(new Term("body", "two"), 1);
/// PhraseQuery pq = builder.build();
/// </code>
/// </summary>
public class PhraseQuery : Query
{
    /// <summary>
    /// A builder for phrase queries.
    /// </summary>
    public class Builder
    {
        private int slop;
        private int maxTerms;
        private readonly IList<Term> terms;
        private readonly IntArrayList positions;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public Builder()
        {
            slop = 0;
            maxTerms = -1;
            terms = new List<Term>();
            positions = new IntArrayList();
        }

        /// <summary>
        /// Set the slop.
        /// </summary>
        /// <seealso cref="PhraseQuery.GetSlop()"/>
        public virtual Builder SetSlop(int slop)
        {
            this.slop = slop;
            return this;
        }

        /// <summary>
        /// <para>
        /// Set the maximum number of terms allowed in the phrase query. This helps prevent excessive
        /// memory usage for very long phrases.
        /// </para>
        /// <para>
        /// If the number of terms added via <see cref="Add(Term)"/> or <see cref="Add(Term, int)"/> exceeds
        /// this threshold, an <see cref="ArgumentException"/> will be thrown.
        /// </para>
        /// </summary>
        public virtual Builder SetMaxTerms(int maxTerms)
        {
            this.maxTerms = maxTerms;
            return this;
        }

        /// <summary>
        /// Adds a term to the end of the query phrase. The relative position of the term is the one
        /// immediately after the last term added.
        /// </summary>
        public virtual Builder Add(Term term)
        {
            return Add(term, positions.IsEmpty() ? 0 : 1 + positions[positions.Count() - 1]);
        }

        /// <summary>
        /// Adds a term to the end of the query phrase. The relative position of the term within the
        /// phrase is specified explicitly, but must be greater than or equal to that of the previously
        /// added term. A greater position allows phrases with gaps (e.g. in connection with stopwords).
        /// If the position is equal, you most likely should be using <see cref="MultiPhraseQuery"/> instead
        /// which only requires one term at each position to match; this class requires all of them.
        /// </summary>
        public virtual Builder Add(Term term, int position)
        {
            Objects.RequireNonNull(term, "Cannot add a null term to PhraseQuery");
            if (position < 0)
            {
                throw new ArgumentException("Positions must be >= 0, got " + position);
            }

            if (positions.IsEmpty() == false)
            {
                int lastPosition = positions[positions.Count() - 1];
                if (position < lastPosition)
                {
                    throw new ArgumentException("Positions must be added in order, got " + position + " after " + lastPosition);
                }
            }

            if (terms.IsEmpty() == false && term.Field().Equals(terms[0].Field()) == false)
            {
                throw new ArgumentException("All terms must be on the same field, got " + term.Field() + " and " + terms[0].Field());
            }

            if (maxTerms > 0 && terms.Count >= maxTerms)
            {
                throw new ArgumentException("The current number of terms is " + terms.Count + ", which exceeds the limit of " + maxTerms);
            }

            terms.Add(term);
            positions.Add(position);
            return this;
        }

        /// <summary>
        /// Build a phrase query based on the terms that have been added.
        /// </summary>
        public virtual PhraseQuery Build()
        {
            Term[] terms = this.terms.ToArray();
            return new PhraseQuery(slop, terms, positions.ToArray());
        }
    }

    private readonly int slop;
    private readonly string field;
    private readonly Term[] terms;
    private readonly int[] positions;
    private PhraseQuery(int slop, Term[] terms, int[] positions)
    {
        if (terms.Length != positions.Length)
        {
            throw new ArgumentException("Must have as many terms as positions");
        }

        if (slop < 0)
        {
            throw new ArgumentException("Slop must be >= 0, got " + slop);
        }

        foreach (Term term in terms)
        {
            Objects.RequireNonNull(term, "Cannot add a null term to PhraseQuery");
        }

        for (int i = 1; i < terms.Length; ++i)
        {
            if (terms[i - 1].Field().Equals(terms[i].Field()) == false)
            {
                throw new ArgumentException("All terms should have the same field");
            }
        }

        foreach (int position in positions)
        {
            if (position < 0)
            {
                throw new ArgumentException("Positions must be >= 0, got " + position);
            }
        }

        for (int i = 1; i < positions.Length; ++i)
        {
            if (positions[i] < positions[i - 1])
            {
                throw new ArgumentException("Positions should not go backwards, got " + positions[i - 1] + " before " + positions[i]);
            }
        }

        this.slop = slop;
        this.terms = terms;
        this.positions = positions;
        this.field = terms.Length == 0 ? null : terms[0].Field();
    }

    private static int[] IncrementalPositions(int length)
    {
        int[] positions = new int[length];
        for (int i = 0; i < length; ++i)
        {
            positions[i] = i;
        }

        return positions;
    }

    private static Term[] ToTerms(string field, params string[] termStrings)
    {
        Term[] terms = new Term[termStrings.Length];
        for (int i = 0; i < terms.Length; ++i)
        {
            Objects.RequireNonNull(termStrings[i], "Cannot add a null term to PhraseQuery");
            terms[i] = new Term(field, termStrings[i]);
        }

        return terms;
    }

    private static Term[] ToTerms(string field, params BytesRef[] termBytes)
    {
        Term[] terms = new Term[termBytes.Length];
        for (int i = 0; i < terms.Length; ++i)
        {
            Objects.RequireNonNull(termBytes[i], "Cannot add a null term to PhraseQuery");
            terms[i] = new Term(field, termBytes[i]);
        }

        return terms;
    }

    /// <summary>
    /// Create a phrase query which will match documents that contain the given list of terms at
    /// consecutive positions in <c>field</c>, and at a maximum edit distance of <c>slop</c>. For
    /// more complicated use-cases, use <see cref="Lucene.Search.PhraseQuery.Builder"/>.
    /// </summary>
    /// <seealso cref="GetSlop()"/>
    public PhraseQuery(int slop, string field, params string[] terms) : this(slop, ToTerms(field, terms), IncrementalPositions(terms.Length))
    {
    }

    /// <summary>
    /// Create a phrase query which will match documents that contain the given list of terms at
    /// consecutive positions in <c>field</c>.
    /// </summary>
    public PhraseQuery(string field, params string[] terms) : this(0, field, terms)
    {
    }

    /// <summary>
    /// Create a phrase query which will match documents that contain the given list of terms at
    /// consecutive positions in <c>field</c>, and at a maximum edit distance of <c>slop</c>. For
    /// more complicated use-cases, use <see cref="Lucene.Search.PhraseQuery.Builder"/>.
    /// </summary>
    /// <seealso cref="GetSlop()"/>
    public PhraseQuery(int slop, string field, params BytesRef[] terms) : this(slop, ToTerms(field, terms), IncrementalPositions(terms.Length))
    {
    }

    /// <summary>
    /// Create a phrase query which will match documents that contain the given list of terms at
    /// consecutive positions in <c>field</c>.
    /// </summary>
    public PhraseQuery(string field, params BytesRef[] terms) : this(0, field, terms)
    {
    }

    /// <summary>
    /// <para>
    /// Return the slop for this <see cref="Lucene.Search.PhraseQuery"/>.
    /// </para>
    /// <para>
    /// The slop is an edit distance between respective positions of terms as defined in this <see cref="Lucene.Search.PhraseQuery"/> and the positions of terms in a document.
    /// </para>
    /// <para>
    /// For instance, when searching for <c>"quick fox"</c>, it is expected that the difference
    /// between the positions of <c>fox</c> and <c>quick</c> is 1. So <c>"a quick brown fox"</c>
    /// would be at an edit distance of 1 since the difference of the positions of <c>fox</c> and
    /// <c>quick</c> is 2. Similarly, <c>"the fox is quick"</c> would be at an edit distance of 3
    /// since the difference of the positions of <c>fox</c> and <c>quick</c> is -2. The slop defines
    /// the maximum edit distance for a document to match.
    /// </para>
    /// <para>
    /// More exact matches are scored higher than sloppier matches, thus search results are sorted
    /// by exactness.
    /// </para>
    /// </summary>
    public virtual int GetSlop()
    {
        return slop;
    }

    /// <summary>
    /// Returns the field this query applies to
    /// </summary>
    public virtual string GetField()
    {
        return field;
    }

    /// <summary>
    /// Returns the list of terms in this phrase.
    /// </summary>
    public virtual Term[] GetTerms()
    {
        return terms;
    }

    /// <summary>
    /// Returns the relative positions of terms in this phrase.
    /// </summary>
    public virtual int[] GetPositions()
    {
        return positions;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (terms.Length == 0)
        {
            return new MatchNoDocsQuery("empty PhraseQuery");
        }
        else if (terms.Length == 1)
        {
            return new TermQuery(terms[0]);
        }
        else if (positions[0] != 0)
        {
            int[] newPositions = new int[positions.Length];
            for (int i = 0; i < positions.Length; ++i)
            {
                newPositions[i] = positions[i] - positions[0];
            }

            return new PhraseQuery(slop, terms, newPositions);
        }
        else
        {
            return base.Rewrite(indexSearcher);
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field) == false)
        {
            return;
        }

        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.MUST, this);
        v.ConsumeTerms(this, terms);
    }

    /// <summary>
    /// Term postings and position information for phrase matching
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public class PostingsAndFreq : IComparable<PostingsAndFreq>
    {
        internal readonly PostingsEnum postings;
        internal readonly ImpactsEnum impacts;
        internal readonly int position;
        internal readonly Term[] terms;
        // for faster comparisons
        internal readonly int nTerms;
        /// <summary>
        /// Creates PostingsAndFreq instance
        /// </summary>
        public PostingsAndFreq(PostingsEnum postings, ImpactsEnum impacts, int position, params Term[] terms)
        {
            this.postings = postings;
            this.impacts = impacts;
            this.position = position;
            nTerms = terms == null ? 0 : terms.Length;
            if (nTerms > 0)
            {
                if (terms.Length == 1)
                {
                    this.terms = terms;
                }
                else
                {
                    Term[] terms2 = new Term[terms.Length];
                    Array.Copy(terms, 0, terms2, 0, terms.Length);
                    Arrays.Sort(terms2);
                    this.terms = terms2;
                }
            }
            else
            {
                this.terms = null;
            }
        }

        public PostingsAndFreq(PostingsEnum postings, ImpactsEnum impacts, int position, IList<Term> terms)
        {
            this.postings = postings;
            this.impacts = impacts;
            this.position = position;
            nTerms = terms == null ? 0 : terms.Count;
            if (nTerms > 0)
            {
                Term[] terms2 = terms.ToArray();
                if (nTerms > 1)
                {
                    Arrays.Sort(terms2);
                }

                this.terms = terms2;
            }
            else
            {
                this.terms = null;
            }
        }

        public virtual int CompareTo(PostingsAndFreq other)
        {
            if (position != other.position)
            {
                return position - other.position;
            }

            if (nTerms != other.nTerms)
            {
                return nTerms - other.nTerms;
            }

            if (nTerms == 0)
            {
                return 0;
            }

            for (int i = 0; i < terms.Length; i++)
            {
                int res = terms[i].CompareTo(other.terms[i]);
                if (res != 0)
                    return res;
            }

            return 0;
        }

        public override int GetHashCode()
        {
            int prime = 31;
            int result = 1;
            result = prime * result + position;
            for (int i = 0; i < nTerms; i++)
            {
                result = prime * result + terms[i].GetHashCode();
            }

            return result;
        }

        public override bool Equals(object obj)
        {
            if (this == obj)
                return true;
            if (obj == null)
                return false;
            if (GetType() != obj.GetType())
                return false;
            PostingsAndFreq other = (PostingsAndFreq)obj;
            if (position != other.position)
                return false;
            if (terms == null)
                return other.terms == null;
            return Arrays.Equals(terms, other.terms);
        }
    }

    /// <summary>
    /// <para>
    /// A guess of the average number of simple operations for the initial seek and buffer refill per
    /// document for the positions of a term. See also <see cref="Lucene.Codecs.Lucene104.Lucene104PostingsReader.BlockPostingsEnum.NextPosition()"/>.
    /// </para>
    /// <para>
    /// Aside: Instead of being constant this could depend among others on <see cref="Lucene.Codecs.Lucene104.Lucene104PostingsFormat.BLOCK_SIZE"/>, <c>TermsEnum.DocFreq()</c>, <c>TermsEnum.TotalTermFreq()</c>, <see cref="DocIdSetIterator.Cost()"/> (expected number of matching docs),
    /// <c>LeafReader.MaxDoc()</c> (total number of docs in the segment), and the seek time and block
    /// size of the device storing the index.
    /// </para>
    /// </summary>
    private static readonly int TERM_POSNS_SEEK_OPS_PER_DOC = 256;
    /// <summary>
    /// Number of simple operations in <see cref="Lucene.Codecs.Lucene104.Lucene104PostingsReader.BlockPostingsEnum.NextPosition()"/>
    /// when no seek or buffer refill is done.
    /// </summary>
    private static readonly int TERM_OPS_PER_POS = 7;
    /// <summary>
    /// Returns an expected cost in simple operations of processing the occurrences of a term in a
    /// document that contains the term. This is for use by <see cref="TwoPhaseIterator.MatchCost"/>
    /// implementations.
    /// </summary>
    /// <param name="termsEnum">The term is the term at which this TermsEnum is positioned.</param>
    public static float TermPositionsCost(TermsEnum termsEnum)
    {
        int docFreq = termsEnum.DocFreq();
        if (Asserts.Enabled && !(docFreq > 0))
            throw new InvalidOperationException("docFreq>0");
        long totalTermFreq = termsEnum.TotalTermFreq();
        float expOccurrencesInMatchingDoc = totalTermFreq / (float)docFreq;
        return TERM_POSNS_SEEK_OPS_PER_DOC + expOccurrencesInMatchingDoc * TERM_OPS_PER_POS;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousPhraseWeight(this, field, searcher, scoreMode, this, boost);
    }

    private sealed class AnonymousPhraseWeight : PhraseWeight
    {
        private TermStates[] states;
        protected override Similarity.SimScorer GetStats(IndexSearcher searcher)
        {
            int[] positions = this.pclass.GetPositions();
            if (positions.Length < 2)
            {
                throw new InvalidOperationException("PhraseWeight does not support less than 2 terms, call rewrite first");
            }
            else if (positions[0] != 0)
            {
                throw new InvalidOperationException("PhraseWeight requires that the first position is 0, call rewrite first");
            }

            states = new TermStates[this.pclass.terms.Length];
            TermStats[] termStats = new TermStats[this.pclass.terms.Length];
            int termUpTo = 0;
            for (int i = 0; i < this.pclass.terms.Length; i++)
            {
                Term term = this.pclass.terms[i];
                states[i] = TermStates.Build(searcher, term, scoreMode.NeedsScores());
                if (scoreMode.NeedsScores())
                {
                    TermStates ts = states[i];
                    if (ts.DocFreq() > 0)
                    {
                        termStats[termUpTo++] = searcher.TermStats(term, ts.DocFreq(), ts.TotalTermFreq());
                    }
                }
            }

            if (termUpTo > 0)
            {
                return similarity.Scorer(boost, searcher.FieldStats(field), ArrayUtil.CopyOfSubArray(termStats, 0, termUpTo));
            }
            else
            {
                // no terms at all, we won't use similarity
                return null;
            }
        }

        protected override PhraseMatcher GetPhraseMatcher(LeafReaderContext context, Similarity.SimScorer scorer, bool exposeOffsets)
        {
            if (Asserts.Enabled && !(this.pclass.terms.Length > 0))
                throw new InvalidOperationException("terms.length>0");
            LeafReader reader = context.Reader();
            PostingsAndFreq[] postingsFreqs = new PostingsAndFreq[this.pclass.terms.Length];
            Terms fieldTerms = reader.Terms(field);
            if (fieldTerms == null)
            {
                return null;
            }

            if (fieldTerms.HasPositions() == false)
            {
                throw new InvalidOperationException("field \"" + field + "\" was indexed without position data; cannot run PhraseQuery (phrase=" + GetQuery() + ")");
            }

            // Reuse single TermsEnum below:
            TermsEnum te = fieldTerms.GetEnumerator();
            float totalMatchCost = 0;
            for (int i = 0; i < this.pclass.terms.Length; i++)
            {
                Term t = this.pclass.terms[i];
                IOSupplier<TermState> supplier = states[i][context];
                TermState state = supplier == null ? null : supplier();
                if (state == null)
                {
                    /* term doesnt exist in this segment */
                    if (Asserts.Enabled && !TermNotInReader(reader, t))
                        throw new InvalidOperationException("no termstate found but term exists in reader");
                    return null;
                }

                te.SeekExact(t.Bytes(), state);
                PostingsEnum postingsEnum;
                ImpactsEnum impactsEnum;
                if (scoreMode == ScoreMode.TOP_SCORES)
                {
                    postingsEnum = impactsEnum = te.Impacts(exposeOffsets ? PostingsEnum.OFFSETS : PostingsEnum.POSITIONS);
                }
                else
                {
                    postingsEnum = te.Postings(null, exposeOffsets ? PostingsEnum.OFFSETS : PostingsEnum.POSITIONS);
                    impactsEnum = new SlowImpactsEnum(postingsEnum);
                }

                postingsFreqs[i] = new PostingsAndFreq(postingsEnum, impactsEnum, this.pclass.positions[i], t);
                totalMatchCost += TermPositionsCost(te);
            }

            // sort by increasing docFreq order
            if (this.pclass.slop == 0)
            {
                ArrayUtil.TimSort(postingsFreqs);
                return new ExactPhraseMatcher(postingsFreqs, scoreMode, scorer, totalMatchCost);
            }
            else
            {
                return new SloppyPhraseMatcher(postingsFreqs, this.pclass.slop, scoreMode, scorer, totalMatchCost, exposeOffsets);
            }
        }

        private new readonly string field;
        private new readonly ScoreMode scoreMode;
        private readonly PhraseQuery pclass;
        private readonly float boost;
        public AnonymousPhraseWeight(Query query, string field, IndexSearcher searcher, ScoreMode scoreMode, PhraseQuery pclass, float boost) : base(query, field, searcher, scoreMode)
        {
            this.field = field;
            this.scoreMode = scoreMode;
            this.pclass = pclass;
            this.boost = boost;
            this.Init();
        }
    }

    // only called from assert
    private static bool TermNotInReader(LeafReader reader, Term term)
    {
        return reader.DocFreq(term) == 0;
    }

    /// <summary>
    /// Prints a user-readable version of this query.
    /// </summary>
    public override string ToString(string f)
    {
        StringBuilder buffer = new StringBuilder();
        if (field != null && !field.Equals(f))
        {
            buffer.Append(field);
            buffer.Append(":");
        }

        buffer.Append("\"");
        int maxPosition;
        if (positions.Length == 0)
        {
            maxPosition = -1;
        }
        else
        {
            maxPosition = positions[positions.Length - 1];
        }

        string[] pieces = new string[maxPosition + 1];
        for (int i = 0; i < terms.Length; i++)
        {
            int pos = positions[i];
            string s = pieces[pos];
            if (s == null)
            {
                s = terms[i].Text();
            }
            else
            {
                s = s + "|" + terms[i].Text();
            }

            pieces[pos] = s;
        }

        for (int i = 0; i < pieces.Length; i++)
        {
            if (i > 0)
            {
                buffer.Append(' ');
            }

            string s = pieces[i];
            if (s == null)
            {
                buffer.Append('?');
            }
            else
            {
                buffer.Append(s);
            }
        }

        buffer.Append("\"");
        if (slop != 0)
        {
            buffer.Append("~");
            buffer.Append(slop);
        }

        return buffer.ToString();
    }

    /// <summary>
    /// Returns true iff <c>o</c> is equal to this.
    /// </summary>
    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((PhraseQuery)other);
    }

    private bool EqualsTo(PhraseQuery other)
    {
        return slop == other.slop && Arrays.Equals(terms, other.terms) && Arrays.Equals(positions, other.positions);
    }

    /// <summary>
    /// Returns a hash code value for this object.
    /// </summary>
    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + slop;
        h = 31 * h + Arrays.GetHashCode(terms);
        h = 31 * h + Arrays.GetHashCode(positions);
        return h;
    }
}
