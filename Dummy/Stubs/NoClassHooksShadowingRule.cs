namespace System;
public class NoClassHooksShadowingRule : TestRule
{
    public override Statement Apply(Statement s, Description d)
    {
        return s;
    }
}