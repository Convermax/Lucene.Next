using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using static Lucene.Tests.Analysis.LookaheadTokenFilter;

namespace Lucene.Tests.Analysis;

public sealed class MockRandomLookaheadTokenFilter : LookaheadTokenFilter<LookaheadTokenFilter.Position>
{
    private static readonly bool Debug = false;
    private readonly ICharTermAttribute termAtt;
    private Random random;
    private readonly long seed;
    public MockRandomLookaheadTokenFilter(Random random, TokenStream @in) : base(@in)
    {
        this.seed = random.NextLong();
        this.random = new Random((int)seed);
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    protected override Position NewPosition()
    {
        return new Position();
    }

    protected override void AfterPosition()
    {
        if (!end && random.NextInt(4) == 2)
        {
            PeekToken();
        }
    }

    public override bool IncrementToken()
    {
        if (Debug)
        {
            JavaSystem.Out.Println("\n" + Thread.CurrentThread.GetName() + ": MRLTF.incrToken");
        }

        if (!end)
        {
            while (true)
            {
                if (random.NextInt(3) == 1)
                {
                    if (!PeekToken())
                    {
                        if (Debug)
                        {
                            JavaSystem.Out.Println("  peek; inputPos=" + inputPos + " END");
                        }

                        break;
                    }

                    if (Debug)
                    {
                        JavaSystem.Out.Println("  peek; inputPos=" + inputPos + " token=" + termAtt);
                    }
                }
                else
                {
                    if (Debug)
                    {
                        JavaSystem.Out.Println("  done peek");
                    }

                    break;
                }
            }
        }

        bool result = NextToken();
        if (result)
        {
            if (Debug)
            {
                JavaSystem.Out.Println("  return nextToken token=" + termAtt);
            }
        }
        else
        {
            if (Debug)
            {
                JavaSystem.Out.Println("  return nextToken END");
            }
        }

        return result;
    }

    public override void Reset()
    {
        base.Reset();
        random = new Random((int)seed);
    }
}
