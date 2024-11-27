namespace System;
public class TestRule
{
    private Func<Statement, Description, Statement> value;

    public TestRule()
    {
    }
    public TestRule(Func<Statement, Description, Statement> value)
    {
        this.value = value;
    }

    public Statement Apply(Statement s, Description d)
    {
        throw new NotImplementedException();
    }
}