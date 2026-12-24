namespace Lucene.Queries.Function.ValueSources;

public abstract class ConstNumberSource : ValueSource
{
    public abstract int GetInt();
    public abstract long GetLong();
    public abstract float GetFloat();
    public abstract double GetDouble();
    public abstract Number GetNumber();
    public abstract bool GetBool();
}
