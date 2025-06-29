namespace System;
public class AssumptionViolatedException : Exception
{
    public AssumptionViolatedException() : base()
    {
    }
    public AssumptionViolatedException(string? message) : base(message)
    {
    }
}