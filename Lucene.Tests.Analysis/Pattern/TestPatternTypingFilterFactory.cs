using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Version = Lucene.Util.Version;

namespace Lucene.Analysis.Pattern;

public class TestPatternTypingFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestFactory()
    {
        Token tokenA1 = new Token("One", 0, 2);
        Token tokenA3 = new Token("forty-two", 11, 13);
        Token tokenB1 = new Token("4-2", 15, 19);
        TokenStream ts = new CannedTokenStream(tokenA1, tokenA3, tokenB1);
        TokenFilterFactory tokenFilterFactory = TokenFilterFactory("patternTyping", Version.LATEST, new StringMockResourceLoader("6 \\b(\\d+)-(\\d+) ::: $1_hnum_$2\n" + "2 \\b(\\w+)-(\\w+) ::: $1_hword_$2"), "patternFile", "patterns.txt");
        ts = tokenFilterFactory.Create(ts);
        AssertTokenStreamContents(ts, new string[] { "One", "forty-two", "4-2" }, null, null, new string[] { "word", "forty_hword_two", "4_hnum_2" }, null, null, null, null, null, false, null, new int[] { 0, 2, 6 });
    }
}
