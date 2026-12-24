namespace J2N;

public abstract class TestRule
{
    public abstract Statement Apply(Statement s, Description d);
}
