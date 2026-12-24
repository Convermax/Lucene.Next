namespace J2N;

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
