using J2N;
using Lucene.Util;

namespace Lucene.Tests.Util;

public class FailOnNonBulkMergesInfoStream : InfoStream
{
    public override void Dispose()
    {
    }

    public override bool IsEnabled(string component)
    {
        return true;
    }

    public override void Message(string component, string message)
    {
        if (Asserts.Enabled && !(!message.Contains("non-bulk merges")))
            throw new InvalidOperationException("!message.Contains(\"non-bulk merges\")");
    }
}
