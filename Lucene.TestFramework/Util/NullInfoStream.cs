using J2N;
using Lucene.Util;

namespace Lucene.Tests.Util;

public class NullInfoStream : InfoStream
{
    public override void Message(string component, string message)
    {
        if (Asserts.Enabled && !(component != null))
            throw new InvalidOperationException("component!=null");
        if (Asserts.Enabled && !(message != null))
            throw new InvalidOperationException("message!=null");
    }

    public override bool IsEnabled(string component)
    {
        if (Asserts.Enabled && !(component != null))
            throw new InvalidOperationException("component!=null");
        // to actually enable logging, we just ignore on message()
        return true;
    }

    public override void Dispose()
    {
    }
}
