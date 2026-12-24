using System.Text;
using J2N.Text;
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public sealed class MockPayloadAnalyzer : Analyzer
{
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer result = new MockTokenizer(MockTokenizer.WHITESPACE, true);
        return new TokenStreamComponents(result, new MockPayloadFilter(result, fieldName));
    }
}

internal sealed class MockPayloadFilter : TokenFilter
{
    internal string fieldName;
    internal int pos;
    internal int i;
    internal readonly PositionIncrementAttribute posIncrAttr;
    internal readonly PayloadAttribute payloadAttr;
    internal readonly CharTermAttribute termAttr;
    public MockPayloadFilter(TokenStream input, string fieldName) : base(input)
    {
        this.fieldName = fieldName;
        pos = 0;
        i = 0;
        posIncrAttr = input.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        payloadAttr = input.AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        termAttr = input.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            payloadAttr.SetPayload(new BytesRef(("pos: " + pos).GetBytes(Encoding.UTF8)));
            int posIncr;
            if (pos == 0 || i % 2 == 1)
            {
                posIncr = 1;
            }
            else
            {
                posIncr = 0;
            }

            posIncrAttr.SetPositionIncrement(posIncr);
            pos += posIncr;
            i++;
            return true;
        }
        else
        {
            return false;
        }
    }

    public override void Reset()
    {
        base.Reset();
        i = 0;
        pos = 0;
    }
}
