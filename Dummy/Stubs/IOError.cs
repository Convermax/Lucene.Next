namespace J2N;

public class IOError : Exception
{
    public IOError(Exception cause) : base(cause?.Message, cause)
    {
    }
}
