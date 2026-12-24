using System.Collections;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Contains static functions that aid the implementation of <see cref="Matches"/> and <see cref="MatchesIterator"/> interfaces.
/// </summary>
public sealed class MatchesUtils
{
    // static functions only
    private MatchesUtils()
    {
    }

    /// <summary>
    /// Indicates a match with no term positions, for example on a Point or DocValues field, or a field
    /// indexed as docs and freqs only
    /// </summary>
    public static readonly Matches MATCH_WITH_NO_TERMS = new AnonymousMatches();
    private sealed class AnonymousMatches : Matches
    {
        public MatchesIterator GetMatches(string field)
        {
            return null;
        }

        public ICollection<Matches> GetSubMatches()
        {
            return Collections.EmptyList<Matches>();
        }

        public IEnumerator<string> GetEnumerator()
        {
            return Collections.EmptyIterator<string>();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    /// <summary>
    /// Amalgamate a collection of <see cref="Matches"/> into a single object
    /// </summary>
    public static Matches FromSubMatches(IList<Matches> subMatches)
    {
        if (subMatches == null || subMatches.IsEmpty())
        {
            return null;
        }

        IList<Matches> sm = subMatches.Stream().Filter((m) => m != MATCH_WITH_NO_TERMS).ToList();
        if (sm.IsEmpty())
        {
            return MATCH_WITH_NO_TERMS;
        }

        if (sm.Count == 1)
        {
            return sm[0];
        }

        return new AnonymousMatches1(sm, subMatches);
    }

    private sealed class AnonymousMatches1 : Matches
    {
        public MatchesIterator GetMatches(string field)
        {
            IList<MatchesIterator> subIterators = new List<MatchesIterator>(sm.Count);
            foreach (Matches m in sm)
            {
                MatchesIterator it = m.GetMatches(field);
                if (it != null)
                {
                    subIterators.Add(it);
                }
            }

            return DisjunctionMatchesIterator.FromSubIterators(subIterators);
        }

        public IEnumerator<string> GetEnumerator()
        {
            // for each sub-match, iterate its fields (it's an Iterable of the fields), and return the
            // distinct set
            return sm.Stream().FlatMap((m) => StreamSupport.Stream(m.Spliterator(), false)).Distinct().GetEnumerator();
        }

        public ICollection<Matches> GetSubMatches()
        {
            return subMatches;
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private readonly IList<Matches> sm;
        private readonly IList<Matches> subMatches;
        public AnonymousMatches1(IList<Matches> sm, IList<Matches> subMatches)
        {
            this.sm = sm;
            this.subMatches = subMatches;
        }
    }

    /// <summary>
    /// Create a Matches for a single field
    /// </summary>
    public static Matches ForField(string field, IOSupplier<MatchesIterator> mis)
    {
        MatchesIterator mi = mis();
        if (mi == null)
        {
            return null;
        }

        return new AnonymousMatches2(field, mis, mi);
    }

    private sealed class AnonymousMatches2 : Matches
    {
        internal bool cached = true;
        public MatchesIterator GetMatches(string f)
        {
            if (Objects.Equals(field, f) == false)
            {
                return null;
            }

            if (cached == false)
            {
                return mis();
            }

            cached = false;
            return mi;
        }

        public IEnumerator<string> GetEnumerator()
        {
            return Collections.Singleton(field).GetEnumerator();
        }

        public ICollection<Matches> GetSubMatches()
        {
            return Collections.EmptyList<Matches>();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private readonly string field;
        private readonly IOSupplier<MatchesIterator> mis;
        private readonly MatchesIterator mi;
        public AnonymousMatches2(string field, IOSupplier<MatchesIterator> mis, MatchesIterator mi)
        {
            this.field = field;
            this.mis = mis;
            this.mi = mi;
        }
    }

    /// <summary>
    /// Create a MatchesIterator that iterates in order over all matches in a set of subiterators
    /// </summary>
    public static MatchesIterator Disjunction(IList<MatchesIterator> subMatches)
    {
        return DisjunctionMatchesIterator.FromSubIterators(subMatches);
    }

    /// <summary>
    /// <para>
    /// Create a MatchesIterator that is a disjunction over a list of terms extracted from a <see cref="BytesRefIterator"/>.
    /// </para>
    /// <para>
    /// Only terms that have at least one match in the given document will be included
    /// </para>
    /// </summary>
    public static MatchesIterator Disjunction(LeafReaderContext context, int doc, Query query, string field, BytesRefIterator terms)
    {
        return DisjunctionMatchesIterator.FromTermsEnum(context, doc, query, field, terms);
    }
}
