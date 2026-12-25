using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Payloads;

public class TestNumericPayloadTokenFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        string test = "The quick red fox jumped over the lazy brown dogs";
        MockTokenizer input = new MockTokenizer(MockTokenizer.Whitespace, false);
        input.SetReader(new StringReader(test));
        NumericPayloadTokenFilter nptf = new NumericPayloadTokenFilter(new WordTokenFilter(input), 3, "D");
        bool seenDogs = false;
        ICharTermAttribute termAtt = nptf.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        ITypeAttribute typeAtt = nptf.GetAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        IPayloadAttribute payloadAtt = nptf.GetAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
        nptf.Reset();
        while (nptf.IncrementToken())
        {
            if (termAtt.ToString().Equals("dogs"))
            {
                seenDogs = true;
                AssertTrue(typeAtt.Type() + " is not equal to " + "D", typeAtt.Type().Equals("D") == true);
                AssertTrue("payloadAtt.getPayload() is null and it shouldn't be", payloadAtt.GetPayload() != null);
                byte[] bytes = payloadAtt.GetPayload().bytes; // safe here to just use the bytes, otherwise we should use offset, length
                AssertTrue(bytes.Length + " does not equal: " + payloadAtt.GetPayload().length, bytes.Length == payloadAtt.GetPayload().length);
                AssertTrue(payloadAtt.GetPayload().offset + " does not equal: " + 0, payloadAtt.GetPayload().offset == 0);
                float pay = PayloadHelper.DecodeFloat(bytes);
                AssertTrue(pay + " does not equal: " + 3, pay == 3);
            }
            else
            {
                AssertTrue(typeAtt.Type() + " is not null and it should be", typeAtt.Type().Equals("word"));
            }
        }

        AssertTrue(seenDogs + " does not equal: " + true, seenDogs == true);
    }

    private sealed class WordTokenFilter : TokenFilter
    {
        private readonly ICharTermAttribute termAtt;
        private readonly ITypeAttribute typeAtt;
        internal WordTokenFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                if (termAtt.ToString().Equals("dogs"))
                    typeAtt.SetType("D");
                return true;
            }
            else
            {
                return false;
            }
        }
    }
}
