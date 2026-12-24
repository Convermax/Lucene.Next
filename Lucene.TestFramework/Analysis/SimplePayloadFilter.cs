using System.Text;
using J2N.Text;
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public sealed class SimplePayloadFilter : TokenFilter
{
    internal int pos;
    internal readonly PayloadAttribute payloadAttr;
    internal readonly CharTermAttribute termAttr;
    public SimplePayloadFilter(TokenStream input) : base(input)
    {
        pos = 0;
        payloadAttr = input.AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        termAttr = input.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            payloadAttr.SetPayload(new BytesRef(("pos: " + pos).GetBytes(Encoding.UTF8)));
            pos++;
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
        pos = 0;
    }
}
