using J2N;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Payloads;

public class TestDelimitedPayloadTokenFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestEncoder()
    {
        System.IO.TextReader reader = new System.IO.StringReader("the|0.1 quick|0.1 red|0.1");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("DelimitedPayload", "encoder", "float").Create(stream);
        stream.Reset();
        while (stream.IncrementToken())
        {
            PayloadAttribute payAttr = stream.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
            AssertNotNull(payAttr);
            byte[] payData = payAttr.GetPayload().bytes;
            AssertNotNull(payData);
            float payFloat = PayloadHelper.DecodeFloat(payData);
            AssertEquals(0.1F, payFloat, 0.0F);
        }

        stream.End();
        stream.Dispose();
    }

    public virtual void TestDelim()
    {
        System.IO.TextReader reader = new System.IO.StringReader("the*0.1 quick*0.1 red*0.1");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("DelimitedPayload", "encoder", "float", "delimiter", "*").Create(stream);
        stream.Reset();
        while (stream.IncrementToken())
        {
            PayloadAttribute payAttr = stream.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
            AssertNotNull(payAttr);
            byte[] payData = payAttr.GetPayload().bytes;
            AssertNotNull(payData);
            float payFloat = PayloadHelper.DecodeFloat(payData);
            AssertEquals(0.1F, payFloat, 0.0F);
        }

        stream.End();
        stream.Dispose();
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("DelimitedPayload", "encoder", "float", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
