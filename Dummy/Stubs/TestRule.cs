namespace System;
public abstract class TestRule
{
    public abstract Statement Apply(Statement s, Description d);
}