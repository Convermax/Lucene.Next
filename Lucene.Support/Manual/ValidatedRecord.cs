namespace Lucene.Support;

public abstract record ValidatedRecord
{
    protected ValidatedRecord()
    {
        Validate();
    }

    protected virtual void Validate()
    {
    }
}
