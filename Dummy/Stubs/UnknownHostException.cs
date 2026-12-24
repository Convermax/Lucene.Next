namespace J2N;

public class UnknownHostException : Exception
{
    public UnknownHostException()
    {
    }

    public UnknownHostException(string message) : base(message)
    {
    }
}
