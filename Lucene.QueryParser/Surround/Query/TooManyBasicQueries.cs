namespace Lucene.QueryParsers.Surround.Query;

public class TooManyBasicQueries : IOException
{
    public TooManyBasicQueries(int maxBasicQueries) : base("Exceeded maximum of " + maxBasicQueries + " basic queries.")
    {
    }
}
