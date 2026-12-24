namespace Lucene.Support;

public class TestGroup : Attribute
{
    public TestGroup(bool enabled, string? sysProperty = null)
    {
        Enabled = enabled;
        SysProperty = sysProperty;
    }

    public bool Enabled { get; }
    public string? SysProperty { get; }
}
