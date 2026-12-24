namespace Lucene.Tests.Util;

public class TestJvmInfo : RandomizedTest
{
    [Fact]
    public virtual void TestEchoJvmInfo()
    {
        JavaSystem.@out.Printf(Locale.ROOT, "This test runs with Java %s (%s, %s %s).%n", JavaSystem.GetProperty("java.version"), JavaSystem.GetProperty("java.vendor"), JavaSystem.GetProperty("java.vm.name"), JavaSystem.GetProperty("java.vm.version"));
    }
}
