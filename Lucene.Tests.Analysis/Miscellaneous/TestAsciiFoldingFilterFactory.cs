using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestAsciiFoldingFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestMultiTermAnalysis()
    {
        TokenFilterFactory factory = new ASCIIFoldingFilterFactory(Collections.EmptyMap<string, string>().ToDictionary());
        TokenStream stream = new CannedTokenStream(new Token("Été", 0, 3));
        stream = factory.Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Ete" });
        stream = new CannedTokenStream(new Token("Été", 0, 3));
        stream = factory.Normalize(stream);
        AssertTokenStreamContents(stream, new string[] { "Ete" });
        factory = new ASCIIFoldingFilterFactory(new Dictionary<string, string>(Collections.SingletonMap("preserveOriginal", "true")));
        stream = new CannedTokenStream(new Token("Été", 0, 3));
        stream = factory.Create(stream);
        AssertTokenStreamContents(stream, new string[] { "Ete", "Été" });
        stream = new CannedTokenStream(new Token("Été", 0, 3));
        stream = factory.Normalize(stream);
        AssertTokenStreamContents(stream, new string[] { "Ete" });
    }
}
