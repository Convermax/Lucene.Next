using J2N;
using J2N.Threading.Atomic;

namespace Lucene.Tests.Util;

internal sealed class TestRuleDelegate<T> : TestRule
    where T : TestRule
{
    private AtomicReference<T> @delegate;
    private TestRuleDelegate(AtomicReference<T> @delegate)
    {
        this.@delegate = @delegate;
    }

    public override Statement Apply(Statement s, Description d)
    {
        return @delegate.Get().Apply(s, d);
    }

    internal static TestRuleDelegate<T> Of<T>(AtomicReference<T> @delegate)
        where T : TestRule
    {
        return new TestRuleDelegate<T>(@delegate);
    }
}
