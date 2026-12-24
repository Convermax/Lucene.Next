namespace Lucene.Queryparser.Surround.Query;

public class TooManyBasicQueries : System.IO.IOException
{
    public TooManyBasicQueries(int maxBasicQueries) : base("Exceeded maximum of " + maxBasicQueries + " basic queries.")
    {
    }
}
