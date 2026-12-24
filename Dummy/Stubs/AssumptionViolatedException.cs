namespace J2N;

public class AssumptionViolatedException : Exception
{
    public AssumptionViolatedException() : base()
    {
    }

    public AssumptionViolatedException(string? message) : base(message)
    {
    }
}
