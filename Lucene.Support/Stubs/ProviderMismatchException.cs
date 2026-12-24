namespace Lucene.Support;

public class ProviderMismatchException : Exception
{
    private object value;

    public ProviderMismatchException(object value)
    {
        this.value = value;
    }
}
