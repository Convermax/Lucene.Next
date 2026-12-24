using J2N;
using Lucene.Analysis;
using Lucene.Tests.Util;

namespace Lucene;

public class TestAssertions : LuceneTestCase
{
    internal class TestTokenStream1 : TokenStream
    {
        public override bool IncrementToken()
        {
            return false;
        }
    }

    internal sealed class TestTokenStream2 : TokenStream
    {
        public override bool IncrementToken()
        {
            return false;
        }
    }

    internal class TestTokenStream3 : TokenStream
    {
        public override bool IncrementToken()
        {
            return false;
        }
    }

    public virtual void TestTokenStreams()
    {
        new TestTokenStream1();
        new TestTokenStream2();
        // The port does not seal the methods that are final in Java, so TokenStream leaves this check out.
        if (typeof(TestTokenStream3).DesiredAssertionStatus())
        {
            ExpectThrows(typeof(InvalidOperationException), (() =>
            {
                new TestTokenStream3();
            }));
        }
    }
}
