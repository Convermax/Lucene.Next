using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.Spell;

/// <summary>
/// <para>
/// Simple automaton-based spellchecker.
/// </para>
/// <para>
/// Candidates are presented directly from the term dictionary, based on Levenshtein distance.
/// This is an alternative to <see cref="SpellChecker"/> if you are using an edit-distance-like metric such
/// as Levenshtein or <see cref="JaroWinklerDistance"/>.
/// </para>
/// <para>
/// A practical benefit of this spellchecker is that it requires no additional datastructures
/// (neither in RAM nor on disk) to do its work.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="LevenshteinAutomata"/>
/// <seealso cref="FuzzyTermsEnum"/>
public class DirectSpellChecker
{
    /// <summary>
    /// <para>
    /// The default IStringDistance, Damerau-Levenshtein distance implemented internally via <see cref="LevenshteinAutomata"/>.
    /// </para>
    /// <para>
    /// Note: this is the fastest distance metric, because Damerau-Levenshtein is used to draw
    /// candidates from the term dictionary: this just re-uses the scoring.
    /// </para>
    /// </summary>
    public static readonly IStringDistance InternalLevenshtein = new LuceneLevenshteinDistance();

    /// <summary>
    /// maximum edit distance for candidate terms
    /// </summary>
    private int maxEdits = LevenshteinAutomata.MaximumSupportedDistance;

    /// <summary>
    /// minimum prefix for candidate terms
    /// </summary>
    private int minPrefix = 1;

    /// <summary>
    /// maximum number of top-N inspections per suggestion
    /// </summary>
    private int maxInspections = 5;

    /// <summary>
    /// minimum accuracy for a term to match
    /// </summary>
    private float accuracy = SpellChecker.DefaultAccuracy;

    /// <summary>
    /// value in [0..1] (or absolute number &gt;= 1) representing the minimum number of documents (of
    /// the total) where a term should appear.
    /// </summary>
    private float thresholdFrequency = 0F;

    /// <summary>
    /// minimum length of a query word to return suggestions
    /// </summary>
    private int minQueryLength = 4;

    /// <summary>
    /// maximum length of a query word to return suggestions
    /// </summary>
    private int maxQueryLength = int.MaxValue;

    /// <summary>
    /// value in [0..1] (or absolute number &gt;= 1) representing the maximum number of documents (of
    /// the total) a query term can appear in to be corrected.
    /// </summary>
    private float maxQueryFrequency = 0.01F;

    /// <summary>
    /// true if the spellchecker should lowercase terms
    /// </summary>
    private bool lowerCaseTerms = true;

    /// <summary>
    /// the comparator to use
    /// </summary>
    private IComparer<SuggestWord> comparator = SuggestWordQueue.DefaultComparator;

    /// <summary>
    /// the string distance to use
    /// </summary>
    private IStringDistance distance = InternalLevenshtein;

    /// <summary>
    /// Creates a DirectSpellChecker with default configuration values
    /// </summary>
    public DirectSpellChecker()
    {
    }

    /// <summary>
    /// Get the maximum number of Levenshtein edit-distances to draw candidate terms from.
    /// </summary>
    public virtual int MaxEdits
    {
        get => maxEdits;
        set
        {
            if (value < 1 || value > LevenshteinAutomata.MaximumSupportedDistance)
                throw new NotSupportedException("Invalid maxEdits");
            this.maxEdits = value;
        }
    }

    /// <summary>
    /// Get the minimal number of characters that must match exactly
    /// </summary>
    public virtual int MinPrefix
    {
        get => minPrefix;
        set => this.minPrefix = value;
    }

    /// <summary>
    /// Get the maximum number of top-N inspections per suggestion
    /// </summary>
    public virtual int MaxInspections
    {
        get => maxInspections;
        set => this.maxInspections = value;
    }

    /// <summary>
    /// Get the minimal accuracy from the IStringDistance for a match
    /// </summary>
    public virtual float Accuracy
    {
        get => accuracy;
        set => this.accuracy = value;
    }

    /// <summary>
    /// Get the minimal threshold of documents a term must appear for a match
    /// </summary>
    public virtual float ThresholdFrequency
    {
        get => thresholdFrequency;
        set
        {
            if (value >= 1F && value != (int)value)
                throw new ArgumentException("Fractional absolute document frequencies are not allowed");
            this.thresholdFrequency = value;
        }
    }

    /// <summary>
    /// Get the minimum length of a query term needed to return suggestions
    /// </summary>
    public virtual int MinQueryLength
    {
        get => minQueryLength;
        set
        {
            if (value > this.maxQueryLength)
                throw new ArgumentException("minQueryLength must not be greater than maxQueryLength");
            this.minQueryLength = value;
        }
    }

    /// <summary>
    /// Get the maximum length of a query term to return suggestions
    /// </summary>
    public virtual int MaxQueryLength
    {
        get => maxQueryLength;
        set
        {
            if (value < this.minQueryLength)
                throw new ArgumentException("maxQueryLength must not be smaller than minQueryLength");
            this.maxQueryLength = value;
        }
    }

    /// <summary>
    /// Get the maximum threshold of documents a query term can appear in order to provide suggestions.
    /// </summary>
    public virtual float MaxQueryFrequency
    {
        get => maxQueryFrequency;
        set
        {
            if (value >= 1F && value != (int)value)
                throw new ArgumentException("Fractional absolute document frequencies are not allowed");
            this.maxQueryFrequency = value;
        }
    }

    /// <summary>
    /// true if the spellchecker should lowercase terms
    /// </summary>
    public virtual bool LowerCaseTerms
    {
        get => lowerCaseTerms;
        set => this.lowerCaseTerms = value;
    }

    /// <summary>
    /// Get the current comparator in use.
    /// </summary>
    public virtual IComparer<SuggestWord> Comparator
    {
        get => comparator;
        set => this.comparator = value;
    }

    /// <summary>
    /// Get the string distance metric in use.
    /// </summary>
    public virtual IStringDistance Distance
    {
        get => distance;
        set => this.distance = value;
    }

    /// <summary>
    /// Calls <see cref="SuggestSimilar(Term, int, IndexReader, SuggestMode)">suggestSimilar(term, numSug, ir, SuggestMode.SUGGEST_WHEN_NOT_IN_INDEX)</see>
    /// </summary>
    public virtual SuggestWord[] SuggestSimilar(Term term, int numSug, IndexReader ir)
    {
        return SuggestSimilar(term, numSug, ir, SuggestMode.SuggestWhenNotInIndex);
    }

    /// <summary>
    /// Calls <see cref="SuggestSimilar(Term, int, IndexReader, SuggestMode, float)">suggestSimilar(term, numSug, ir, suggestMode, this.accuracy)</see>
    /// </summary>
    public virtual SuggestWord[] SuggestSimilar(Term term, int numSug, IndexReader ir, SuggestMode suggestMode)
    {
        return SuggestSimilar(term, numSug, ir, suggestMode, this.accuracy);
    }

    /// <summary>
    /// <para>
    /// Suggest similar words.
    /// </para>
    /// <para>
    /// Unlike <see cref="SpellChecker"/>, the similarity used to fetch the most relevant terms is an edit
    /// distance, therefore typically a low value for numSug will work very well.
    /// </para>
    /// </summary>
    /// <param name="term">Term you want to spell check on</param>
    /// <param name="numSug">the maximum number of suggested words</param>
    /// <param name="ir">IndexReader to find terms from</param>
    /// <param name="suggestMode">specifies when to return suggested words</param>
    /// <param name="accuracy">return only suggested words that match with this similarity</param>
    /// <returns>sorted list of the suggested words according to the comparator</returns>
    /// <exception cref="IOException">If there is a low-level I/O error.</exception>
    public virtual SuggestWord[] SuggestSimilar(Term term, int numSug, IndexReader ir, SuggestMode suggestMode, float accuracy)
    {
        CharsRefBuilder spare = new CharsRefBuilder();
        string text = term.Text;

        int textLength = text.CodePointCount(0, text.Length);
        if (textLength < minQueryLength || textLength > maxQueryLength)
        {
            return new SuggestWord[0];
        }

        if (lowerCaseTerms)
        {
            term = new Term(term.Field, text.ToLowerCase(Locale.Root));
        }

        int docfreq = ir.GetDocFreq(term);

        if (suggestMode == SuggestMode.SuggestWhenNotInIndex && docfreq > 0)
        {
            return new SuggestWord[0];
        }

        int maxDoc = ir.MaxDoc;

        if (maxQueryFrequency >= 1F && docfreq > maxQueryFrequency)
        {
            return new SuggestWord[0];
        }
        else if (docfreq > (int)Math.Ceiling(maxQueryFrequency * (float)maxDoc))
        {
            return new SuggestWord[0];
        }

        if (suggestMode != SuggestMode.SuggestMorePopular)
            docfreq = 0;

        if (thresholdFrequency >= 1F)
        {
            docfreq = Math.Max(docfreq, (int)thresholdFrequency);
        }
        else if (thresholdFrequency > 0F)
        {
            docfreq = Math.Max(docfreq, (int)(thresholdFrequency * (float)maxDoc) - 1);
        }

        ICollection<ScoreTerm> terms = null;
        int inspections = numSug * maxInspections;

        // try ed=1 first, in case we get lucky
        terms = SuggestSimilar(term, inspections, ir, docfreq, 1, accuracy, spare);
        if (maxEdits > 1 && terms.Count < inspections)
        {
            HashSet<ScoreTerm> moreTerms = new HashSet<ScoreTerm>();
            moreTerms.AddAll(terms);
            moreTerms.AddAll(SuggestSimilar(term, inspections, ir, docfreq, maxEdits, accuracy, spare));
            terms = moreTerms;
        }

        // create the suggestword response, sort it, and trim it to size.
        SuggestWord[] suggestions = new SuggestWord[terms.Count];
        int index = suggestions.Length - 1;
        foreach (ScoreTerm s in terms)
        {
            SuggestWord suggestion = new SuggestWord();
            if (s.TermAsString == null)
            {
                spare.CopyUTF8Bytes(s.Term);
                s.TermAsString = spare.ToString();
            }

            suggestion.String = s.TermAsString;
            suggestion.Score = s.Score;
            suggestion.Freq = s.Docfreq;
            suggestions[index--] = suggestion;
        }

        ArrayUtil.TimSort(suggestions, Collections.ReverseOrder(comparator));
        if (numSug < suggestions.Length)
        {
            SuggestWord[] trimmed = new SuggestWord[numSug];
            Array.Copy(suggestions, 0, trimmed, 0, numSug);
            suggestions = trimmed;
        }

        return suggestions;
    }

    /// <summary>
    /// Provide spelling corrections based on several parameters.
    /// </summary>
    /// <param name="term">The term to suggest spelling corrections for</param>
    /// <param name="numSug">The maximum number of spelling corrections</param>
    /// <param name="ir">The index reader to fetch the candidate spelling corrections from</param>
    /// <param name="docfreq">The minimum document frequency a potential suggestion need to have in order to
    ///     be included</param>
    /// <param name="editDistance">The maximum edit distance candidates are allowed to have</param>
    /// <param name="accuracy">The minimum accuracy a suggested spelling correction needs to have in order to
    ///     be included</param>
    /// <param name="spare">a chars scratch</param>
    /// <returns>a collection of spelling corrections sorted by <c>ScoreTerm</c>'s natural order.</returns>
    /// <exception cref="IOException">If I/O related errors occur</exception>
    protected virtual ICollection<ScoreTerm> SuggestSimilar(Term term, int numSug, IndexReader ir, int docfreq, int editDistance, float accuracy, CharsRefBuilder spare)
    {
        Terms terms = MultiTerms.GetTerms(ir, term.Field);
        if (terms == null)
        {
            return Collections.EmptyList<ScoreTerm>();
        }

        FuzzyTermsEnum e = new FuzzyTermsEnum(terms, term, editDistance, Math.Max(minPrefix, editDistance - 1), true);
        JavaPriorityQueue<ScoreTerm> stQueue = new JavaPriorityQueue<ScoreTerm>();

        BytesRef queryTerm = new BytesRef(term.Text);
        BytesRef candidateTerm;
        ScoreTerm st = new ScoreTerm();
        while ((candidateTerm = e.Next()) != null)
        {
            // For FuzzyQuery, boost is the score:
            float score = e.Boost;
            // ignore uncompetitive hits
            if (stQueue.Count >= numSug && score <= stQueue.Peek().Boost)
            {
                continue;
            }

            // ignore exact match of the same term
            if (queryTerm.BytesEquals(candidateTerm))
            {
                continue;
            }

            int df = e.DocFreq;

            // check docFreq if required
            if (df <= docfreq)
            {
                continue;
            }

            string termAsString;
            if (distance == InternalLevenshtein)
            {
                // delay creating strings until the end
                termAsString = null;
            }
            else
            {
                spare.CopyUTF8Bytes(candidateTerm);
                termAsString = spare.ToString();
                score = distance.GetDistance(term.Text, termAsString);
            }

            if (score < accuracy)
            {
                continue;
            }

            // add new entry in PQ
            st.Term = BytesRef.DeepCopyOf(candidateTerm);
            st.Boost = score;
            st.Docfreq = df;
            st.TermAsString = termAsString;
            st.Score = score;
            stQueue.Offer(st);
            // possibly drop entries from queue
            st = (stQueue.Count > numSug) ? stQueue.Poll() : new ScoreTerm();
            e.SetMaxNonCompetitiveBoost((stQueue.Count >= numSug) ? stQueue.Peek().Boost : float.NegativeInfinity);
        }

        return stQueue.ToArray();
    }

    /// <summary>
    /// Holds a spelling correction for internal usage inside <see cref="DirectSpellChecker"/>.
    /// </summary>
    protected internal class ScoreTerm : IComparable<ScoreTerm>
    {
        /// <summary>
        /// The actual spellcheck correction.
        /// </summary>
        public BytesRef Term;

        /// <summary>
        /// The boost representing the similarity from the FuzzyTermsEnum (internal similarity score)
        /// </summary>
        public float Boost;

        /// <summary>
        /// The df of the spellcheck correction.
        /// </summary>
        public int Docfreq;

        /// <summary>
        /// The spellcheck correction represented as string, can be <c>null</c>.
        /// </summary>
        public string TermAsString;

        /// <summary>
        /// The similarity score.
        /// </summary>
        public float Score;

        /// <summary>
        /// Constructor.
        /// </summary>
        public ScoreTerm()
        {
        }

        public virtual int CompareTo(ScoreTerm other)
        {
            if (Term.BytesEquals(other.Term))
            {
                return 0; // consistent with equals
            }

            if (this.Boost == other.Boost)
            {
                return other.Term.CompareTo(this.Term);
            }
            else
            {
                return FloatUtils.Compare(this.Boost, other.Boost);
            }
        }

        public override int GetHashCode()
        {
            int prime = 31;
            int result = 1;
            result = prime * result + ((Term == null) ? 0 : Term.GetHashCode());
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
            ScoreTerm other = (ScoreTerm)obj;
            if (Term == null)
            {
                if (other.Term != null)
                    return false;
            }
            else if (!Term.BytesEquals(other.Term))
                return false;
            return true;
        }
    }
}
