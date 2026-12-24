using Lucene.Analysis.Snowball;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestKeywordRepeatFilter : BaseTokenStreamTestCase
{
    public virtual void TestBasic()
    {
        TokenStream ts = new RemoveDuplicatesTokenFilter(new SnowballFilter(new KeywordRepeatFilter(WhitespaceMockTokenizer("the birds are flying")), "English"));
        AssertTokenStreamContents(ts, new string[] { "the", "birds", "bird", "are", "flying", "fli" }, new int[] { 1, 1, 0, 1, 1, 0 });
    }

    public virtual void TestComposition()
    {
        TokenStream ts = new RemoveDuplicatesTokenFilter(new SnowballFilter(new KeywordRepeatFilter(new KeywordRepeatFilter(WhitespaceMockTokenizer("the birds are flying"))), "English"));
        AssertTokenStreamContents(ts, new string[] { "the", "birds", "bird", "are", "flying", "fli" }, new int[] { 1, 1, 0, 1, 1, 0 });
    }
}
