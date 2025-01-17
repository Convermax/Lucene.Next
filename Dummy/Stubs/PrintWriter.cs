namespace System;
public class PrintWriter:StreamWriter
{
    public PrintWriter(Writer w):base((Stream)null)
    {
    }
    public PrintWriter(StringWriter w) : base((Stream)null)
    {
    }

    public PrintWriter(Writer w, bool v) : this(w)
    {
    }
}