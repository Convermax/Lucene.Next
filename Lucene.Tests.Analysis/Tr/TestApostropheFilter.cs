using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Tr;

public class TestApostropheFilter : BaseTokenStreamTestCase
{
    public virtual void DoTestApostropheFilter()
    {
        TokenStream stream = WhitespaceMockTokenizer("Türkiye'de 2003'te Van Gölü'nü gördüm");
        stream = new TurkishLowerCaseFilter(stream);
        stream = new ApostropheFilter(stream);
        AssertTokenStreamContents(stream, new string[] { "türkiye", "2003", "van", "gölü", "gördüm" });
    }
}
