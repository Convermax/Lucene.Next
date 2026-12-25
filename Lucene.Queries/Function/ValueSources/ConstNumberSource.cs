namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <c>ConstNumberSource</c> is the base class for all constant numbers
/// </summary>
public abstract class ConstNumberSource : ValueSource
{
    public abstract int GetInt();
    public abstract long GetLong();
    public abstract float GetFloat();
    public abstract double GetDouble();
    public abstract Number Number { get; }
    public abstract bool GetBool();
}
