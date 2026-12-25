using Lucene.Analysis.TokenAttributes;
using Lucene.Search;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Boost;

public class TestDelimitedBoostTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestBoosts()
    {
        string test = "The quick|0.4 red|0.5 fox|0.2 jumped|0.1 over the lazy|0.8 brown|0.9 dogs|0.9";
        DelimitedBoostTokenFilter filter = new DelimitedBoostTokenFilter(WhitespaceMockTokenizer(test), DelimitedBoostTokenFilterFactory.DEFAULT_DELIMITER);
        ICharTermAttribute termAtt = filter.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        IBoostAttribute boostAtt = filter.AddAttribute<IBoostAttribute>(typeof(IBoostAttribute));
        filter.Reset();
        AssertTermEquals("The", filter, termAtt, boostAtt, 1.0F);
        AssertTermEquals("quick", filter, termAtt, boostAtt, 0.4F);
        AssertTermEquals("red", filter, termAtt, boostAtt, 0.5F);
        AssertTermEquals("fox", filter, termAtt, boostAtt, 0.2F);
        AssertTermEquals("jumped", filter, termAtt, boostAtt, 0.1F);
        AssertTermEquals("over", filter, termAtt, boostAtt, 1.0F);
        AssertTermEquals("the", filter, termAtt, boostAtt, 1.0F);
        AssertTermEquals("lazy", filter, termAtt, boostAtt, 0.8F);
        AssertTermEquals("brown", filter, termAtt, boostAtt, 0.9F);
        AssertTermEquals("dogs", filter, termAtt, boostAtt, 0.9F);
        AssertFalse(filter.IncrementToken());
        filter.End();
        filter.Dispose();
    }

    public virtual void TestNext()
    {
        string test = "The quick|0.1 red|0.2 fox|0.3 jumped|0.4 over the lazy|0.5 brown|0.6 dogs|0.6";
        DelimitedBoostTokenFilter filter = new DelimitedBoostTokenFilter(WhitespaceMockTokenizer(test), DelimitedBoostTokenFilterFactory.DEFAULT_DELIMITER);
        filter.Reset();
        AssertTermEquals("The", filter, 1.0F);
        AssertTermEquals("quick", filter, 0.1F);
        AssertTermEquals("red", filter, 0.2F);
        AssertTermEquals("fox", filter, 0.3F);
        AssertTermEquals("jumped", filter, 0.4F);
        AssertTermEquals("over", filter, 1.0F);
        AssertTermEquals("the", filter, 1.0F);
        AssertTermEquals("lazy", filter, 0.5F);
        AssertTermEquals("brown", filter, 0.6F);
        AssertTermEquals("dogs", filter, 0.6F);
        AssertFalse(filter.IncrementToken());
        filter.End();
        filter.Dispose();
    }

    internal virtual void AssertTermEquals(string expected, TokenStream stream, float expectedBoost)
    {
        ICharTermAttribute termAtt = stream.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        IBoostAttribute boostAtt = stream.AddAttribute<IBoostAttribute>(typeof(IBoostAttribute));
        AssertTrue(stream.IncrementToken());
        AssertEquals(expected, termAtt.ToString());
        float actualBoost = boostAtt.GetBoost();
        AssertTrue(actualBoost + " does not equal: " + expectedBoost, actualBoost == expectedBoost);
    }

    internal virtual void AssertTermEquals(string expected, TokenStream stream, ICharTermAttribute termAtt, IBoostAttribute boostAtt, float expectedBoost)
    {
        AssertTrue(stream.IncrementToken());
        AssertEquals(expected, termAtt.ToString());
        float actualBoost = boostAtt.GetBoost();
        AssertTrue(actualBoost + " does not equal: " + expectedBoost, actualBoost == expectedBoost);
    }
}
