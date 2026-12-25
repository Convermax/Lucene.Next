using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestDelimitedTermFrequencyTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestTermFrequency()
    {
        string test = "The quick|40 red|4 fox|06 jumped|1 over the lazy|2 brown|123 dogs|1024";
        DelimitedTermFrequencyTokenFilter filter = new DelimitedTermFrequencyTokenFilter(WhitespaceMockTokenizer(test));
        ICharTermAttribute termAtt = filter.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        ITermFrequencyAttribute tfAtt = filter.GetAttribute<ITermFrequencyAttribute>(typeof(ITermFrequencyAttribute));
        filter.Reset();
        AssertTermEquals("The", filter, termAtt, tfAtt, 1);
        AssertTermEquals("quick", filter, termAtt, tfAtt, 40);
        AssertTermEquals("red", filter, termAtt, tfAtt, 4);
        AssertTermEquals("fox", filter, termAtt, tfAtt, 6);
        AssertTermEquals("jumped", filter, termAtt, tfAtt, 1);
        AssertTermEquals("over", filter, termAtt, tfAtt, 1);
        AssertTermEquals("the", filter, termAtt, tfAtt, 1);
        AssertTermEquals("lazy", filter, termAtt, tfAtt, 2);
        AssertTermEquals("brown", filter, termAtt, tfAtt, 123);
        AssertTermEquals("dogs", filter, termAtt, tfAtt, 1024);
        AssertFalse(filter.IncrementToken());
        filter.End();
        filter.Dispose();
    }

    public virtual void TestInvalidNegativeTf()
    {
        string test = "foo bar|-20";
        DelimitedTermFrequencyTokenFilter filter = new DelimitedTermFrequencyTokenFilter(WhitespaceMockTokenizer(test));
        ICharTermAttribute termAtt = filter.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        ITermFrequencyAttribute tfAtt = filter.GetAttribute<ITermFrequencyAttribute>(typeof(ITermFrequencyAttribute));
        filter.Reset();
        AssertTermEquals("foo", filter, termAtt, tfAtt, 1);
        ArgumentException iae = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => filter.IncrementToken());
        AssertEquals("Term frequency must be 1 or greater; got -20", iae.GetMessage());
    }

    public virtual void TestInvalidFloatTf()
    {
        string test = "foo bar|1.2";
        DelimitedTermFrequencyTokenFilter filter = new DelimitedTermFrequencyTokenFilter(WhitespaceMockTokenizer(test));
        ICharTermAttribute termAtt = filter.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        ITermFrequencyAttribute tfAtt = filter.GetAttribute<ITermFrequencyAttribute>(typeof(ITermFrequencyAttribute));
        filter.Reset();
        AssertTermEquals("foo", filter, termAtt, tfAtt, 1);
        ExpectThrows<NumberFormatException>(typeof(NumberFormatException), () => filter.IncrementToken());
    }

    internal virtual void AssertTermEquals(string expected, TokenStream stream, ICharTermAttribute termAtt, ITermFrequencyAttribute tfAtt, int expectedTf)
    {
        AssertTrue(stream.IncrementToken());
        AssertEquals(expected, termAtt.ToString());
        AssertEquals(expectedTf, tfAtt.GetTermFrequency());
    }
}
