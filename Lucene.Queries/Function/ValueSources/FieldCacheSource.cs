namespace Lucene.Queries.Function.ValueSources;

public abstract class FieldCacheSource : ValueSource
{
    protected readonly string field;
    public FieldCacheSource(string field)
    {
        this.field = field;
    }

    public virtual string GetField()
    {
        return field;
    }

    public override string Description()
    {
        return field;
    }

    public override bool Equals(object o)
    {
        if (!(o is FieldCacheSource other))
            return false;
        return this.field.Equals(other.field);
    }

    public override int GetHashCode()
    {
        return field.GetHashCode();
    }
}
