using Number = System.DummyNumber;

namespace Lucene.Queries.Function.Valuesource;

public abstract class ConstNumberSource : ValueSource
{
    public abstract int GetInt();
    public abstract long GetLong();
    public abstract float GetFloat();
    public abstract double GetDouble();
    public abstract Number GetNumber();
    public abstract bool GetBool();
}
