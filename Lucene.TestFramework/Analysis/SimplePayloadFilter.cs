using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public sealed class SimplePayloadFilter : TokenFilter
{
    internal int pos;
    internal readonly IPayloadAttribute payloadAttr;
    internal readonly ICharTermAttribute termAttr;
    public SimplePayloadFilter(TokenStream input) : base(input)
    {
        pos = 0;
        payloadAttr = input.AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
        termAttr = input.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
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
