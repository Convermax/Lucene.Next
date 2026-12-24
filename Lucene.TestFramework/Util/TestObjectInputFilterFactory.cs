using J2N;

namespace Lucene.Tests.Util;

public sealed class TestObjectInputFilterFactory : BinaryOperator<ObjectInputFilter>
{
    /// <summary>
    /// An {@link ObjectInputFilter} that rejects any deserialization.
    /// </summary>
    public static readonly ObjectInputFilter DENY_ALL_FILTER = ((_) => Status.REJECTED);
    public ObjectInputFilter Apply(ObjectInputFilter curr, ObjectInputFilter next)
    {
        // if Gradle's deserializer is on the stack, return next filter (which is obviously null):
        if (StackWalker.GetInstance().Walk(((s) => s.AnyMatch(f => TestObjectInputFilterFactory.IsGradleSerializerStackFrame(f)))))
        {
            return next;
        }

        // if no filter was configured, return our filter that rejects all deserialization:
        if (curr == null && next == null)
        {
            return DENY_ALL_FILTER;
        }

        // if code installs its own filter return it:
        return next;
    }

    private static bool IsGradleSerializerStackFrame(J2N.StackFrame f)
    {
        string methodName = f.GetMethodName(), className = f.GetClassName();
        return ("deserializeWorker".Equals(methodName) && "org.gradle.process.internal.worker.messaging.WorkerConfigSerializer".Equals(className));
    }
}
