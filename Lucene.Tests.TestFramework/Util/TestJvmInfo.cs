using J2N;

namespace Lucene.Tests.Util;

public class TestJvmInfo : RandomizedTest
{
    [Fact]
    public virtual void TestEchoJvmInfo()
    {
        DummySystem.@out.Printf(Locale.ROOT, "This test runs with Java %s (%s, %s %s).%n", DummySystem.GetProperty("java.version"), DummySystem.GetProperty("java.vendor"), DummySystem.GetProperty("java.vm.name"), DummySystem.GetProperty("java.vm.version"));
    }
}
