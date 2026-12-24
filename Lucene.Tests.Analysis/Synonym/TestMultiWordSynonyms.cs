using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Version = Lucene.Util.Version;

namespace Lucene.Analysis.Synonym;

public class TestMultiWordSynonyms : BaseTokenStreamFactoryTestCase
{
    public virtual void DoTestMultiWordSynonyms()
    {
        System.IO.TextReader reader = new System.IO.StringReader("a e");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Synonym", Version.LATEST, new StringMockResourceLoader("a b c,d"), "synonyms", "synonyms.txt").Create(stream);
        // This fails because ["e","e"] is the value of the token stream
        AssertTokenStreamContents(stream, new string[] { "a", "e" });
    }
}
