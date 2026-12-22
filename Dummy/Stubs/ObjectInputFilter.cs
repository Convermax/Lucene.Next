namespace System;

public delegate Status ObjectInputFilter(object filterInfo);

public enum Status
{
    UNDECIDED,
    ALLOWED,
    REJECTED
}
