namespace J2N;

public delegate Status ObjectInputFilter(object filterInfo);

public enum Status
{
    UNDECIDED,
    ALLOWED,
    REJECTED
}
