using Lucene.Search;

namespace Lucene.Tests.Search;

public class AssertingMatches : Matches
{
    private readonly Matches @in;
    public AssertingMatches(Matches matches)
    {
        this.@in = matches;
    }

    public virtual MatchesIterator GetMatches(string field)
    {
        MatchesIterator mi = @in.GetMatches(field);
        if (mi == null)
            return null;
        return new AssertingMatchesIterator(mi);
    }

    public virtual ICollection<Matches> GetSubMatches()
    {
        return Collections.Singleton(@in);
    }

    public virtual IEnumerator<string> GetEnumerator()
    {
        return @in.GetEnumerator();
    }

    public static Matches UnWrap(Matches m)
    {
        while (m is AssertingMatches)
        {
            m = (((AssertingMatches)(m)).@in);
        }

        return m;
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
