using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Analysis.Synonym;

public class TestMultiWordSynonyms : BaseTokenStreamFactoryTestCase
{
    public virtual void DoTestMultiWordSynonyms()
    {
        TextReader reader = new StringReader("a e");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("Synonym", Version.Latest, new StringMockResourceLoader("a b c,d"), "synonyms", "synonyms.txt").Create(stream);
        // This fails because ["e","e"] is the value of the token stream
        AssertTokenStreamContents(stream, new string[] { "a", "e" });
    }
}
