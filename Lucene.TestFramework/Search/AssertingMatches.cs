using System.Collections;
using Lucene.Search;

namespace Lucene.Tests.Search;

public class AssertingMatches : IMatches
{
    private readonly IMatches @in;
    public AssertingMatches(IMatches matches)
    {
        this.@in = matches;
    }

    public virtual IMatchesIterator GetMatches(string field)
    {
        IMatchesIterator mi = @in.GetMatches(field);
        if (mi == null)
            return null;
        return new AssertingMatchesIterator(mi);
    }

    public virtual ICollection<IMatches> GetSubMatches()
    {
        return Collections.Singleton(@in);
    }

    public virtual IEnumerator<string> GetEnumerator()
    {
        return @in.GetEnumerator();
    }

    public static IMatches UnWrap(IMatches m)
    {
        while (m is AssertingMatches)
        {
            m = ((AssertingMatches)m).@in;
        }

        return m;
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
