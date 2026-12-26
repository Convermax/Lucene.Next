using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestDateRecognizerFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        string test = "The red fox jumped over the lazy dogs on 7/11/2006 The dogs finally reacted on 7/12/2006";
        DateFormat dateFormat = new SimpleDateFormat("MM/dd/yyyy", Locale.English);
        using (TokenStream ts = new DateRecognizerFilter(WhitespaceMockTokenizer(test), dateFormat))
        {
            AssertStreamHasNumberOfTokens(ts, 2);
        }
    }
}
