using Lucene.Search;
using Lucene.Util;

namespace Lucene.Tests.Search;

public sealed class AssertingAcceptDocs : AcceptDocs
{
    /// <summary>
    /// Wrap the given {@link AcceptDocs} with assertions.
    /// </summary>
    public static AcceptDocs Wrap(AcceptDocs acceptDocs)
    {
        if (acceptDocs is AssertingAcceptDocs assertingAcceptDocs)
        {
            return assertingAcceptDocs;
        }
        else
        {
            return new AssertingAcceptDocs(acceptDocs);
        }
    }

    private readonly AcceptDocs acceptDocs;
    private readonly ThreadWrapper creationThread = Thread.CurrentThread;
    private AssertingAcceptDocs(AcceptDocs acceptDocs)
    {
        this.acceptDocs = acceptDocs;
    }

    public override IBits GetBits()
    {
        if (Asserts.Enabled && !(Thread.CurrentThread == creationThread))
            throw new InvalidOperationException("Usage of AcceptDocs should be confined to a single thread");
        return acceptDocs.GetBits();
    }

    public override DocIdSetIterator GetIterator()
    {
        if (Asserts.Enabled && !(Thread.CurrentThread == creationThread))
            throw new InvalidOperationException("Usage of AcceptDocs should be confined to a single thread");
        DocIdSetIterator iterator = acceptDocs.GetIterator();
        if (Asserts.Enabled && !(iterator.DocID == -1))
            throw new InvalidOperationException("Iterator must be unpositioned");
        return iterator;
    }

    public override int Cost
    {
        get
        {
            if (Asserts.Enabled && !(Thread.CurrentThread == creationThread))
                throw new InvalidOperationException("Usage of AcceptDocs should be confined to a single thread");
            return acceptDocs.Cost;
        }
    }
}
