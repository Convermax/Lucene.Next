namespace Lucene.Support;

public delegate Status ObjectInputFilter(object filterInfo);

public enum Status
{
    UNDECIDED,
    ALLOWED,
    REJECTED
}
