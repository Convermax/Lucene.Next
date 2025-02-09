namespace System;
public class PrintWriter:StreamWriter
{
    public PrintWriter(TextWriter w):base((Stream)null)
    {
    }
    public PrintWriter(StringWriter w) : base((Stream)null)
    {
    }

    public PrintWriter(TextWriter w, bool v) : this(w)
    {
    }
}