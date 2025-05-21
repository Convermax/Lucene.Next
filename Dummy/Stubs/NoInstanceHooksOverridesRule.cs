namespace System;
public class NoInstanceHooksOverridesRule : TestRule
{
    public override Statement Apply(Statement s, Description d)
    {
        return s;
    }
}