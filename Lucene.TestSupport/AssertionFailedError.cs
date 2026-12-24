namespace Lucene.Support;

public class AssertionFailedError : global::Xunit.Sdk.XunitException
{
    public AssertionFailedError(string message) : base(message)
    {
    }

    public AssertionFailedError(string message, Exception? cause) : base(message, cause)
    {
    }
}
