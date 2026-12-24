namespace Lucene.Support;

public class SAXException : Exception
{
    public SAXException()
    {
    }

    public SAXException(string message) : base(message)
    {
    }

    public SAXException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public SAXException(Exception innerException) : base(innerException?.Message, innerException)
    {
    }
}
