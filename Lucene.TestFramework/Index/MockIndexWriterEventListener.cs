using Lucene.Index;

namespace Lucene.Tests.Index;

public class MockIndexWriterEventListener : IIndexWriterEventListener
{
    private bool beginMergeCalled = false;
    private bool endMergeCalled = false;
    public virtual void BeginMergeOnFullFlush(MergePolicy.MergeSpecification merge)
    {
        beginMergeCalled = true;
    }

    public virtual void EndMergeOnFullFlush(MergePolicy.MergeSpecification merge)
    {
        endMergeCalled = true;
    }

    public virtual bool IsEventsRecorded()
    {
        return beginMergeCalled && endMergeCalled;
    }
}
