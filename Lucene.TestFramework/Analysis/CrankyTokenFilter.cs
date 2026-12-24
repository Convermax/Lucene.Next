using J2N;
using Lucene.Analysis;

namespace Lucene.Tests.Analysis;

public sealed class CrankyTokenFilter : TokenFilter
{
    internal readonly Random random;
    internal int thingToDo;
    /// <summary>
    /// Creates a new CrankyTokenFilter
    /// </summary>
    public CrankyTokenFilter(TokenStream input, Random random) : base(input)
    {
        this.random = random;
    }

    public override bool IncrementToken()
    {
        if (thingToDo == 0 && random.NextBoolean())
        {
            throw new System.IO.IOException("Fake IOException from TokenStream.incrementToken()");
        }

        return input.IncrementToken();
    }

    public override void End()
    {
        base.End();
        if (thingToDo == 1 && random.NextBoolean())
        {
            throw new System.IO.IOException("Fake IOException from TokenStream.end()");
        }
    }

    public override void Reset()
    {
        base.Reset();
        thingToDo = random.NextInt(100);
        if (thingToDo == 2 && random.NextBoolean())
        {
            throw new System.IO.IOException("Fake IOException from TokenStream.reset()");
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        if (thingToDo == 3 && random.NextBoolean())
        {
            throw new System.IO.IOException("Fake IOException from TokenStream.close()");
        }
    }
}
