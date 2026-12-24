using J2N;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Payloads;

public class TestTypeAsPayloadTokenFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        string test = "The quick red fox jumped over the lazy brown dogs";
        TypeAsPayloadTokenFilter nptf = new TypeAsPayloadTokenFilter(new WordTokenFilter(WhitespaceMockTokenizer(test)));
        int count = 0;
        CharTermAttribute termAtt = nptf.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        TypeAttribute typeAtt = nptf.GetAttribute<TypeAttribute>(typeof(TypeAttribute));
        PayloadAttribute payloadAtt = nptf.GetAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        nptf.Reset();
        while (nptf.IncrementToken())
        {
            AssertTrue(typeAtt.Type() + " is not null and it should be", typeAtt.Type().Equals(Convert.ToString(CharUtils.ToUpper(termAtt.Buffer[0]))));
            AssertTrue("nextToken.getPayload() is null and it shouldn't be", payloadAtt.GetPayload() != null);
            string type = payloadAtt.GetPayload().Utf8ToString();
            AssertTrue(type + " is not equal to " + typeAtt.Type(), type.Equals(typeAtt.Type()));
            count++;
        }

        AssertTrue(count + " does not equal: " + 10, count == 10);
    }

    private sealed class WordTokenFilter : TokenFilter
    {
        private readonly CharTermAttribute termAtt;
        private readonly TypeAttribute typeAtt;
        internal WordTokenFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                typeAtt.SetType(Convert.ToString(CharUtils.ToUpper(termAtt.Buffer[0])));
                return true;
            }
            else
            {
                return false;
            }
        }
    }
}
