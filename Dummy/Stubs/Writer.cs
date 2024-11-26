
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace System;
public class Writer : IDisposable
{
    public void Dispose()
    {
        throw new NotImplementedException();
    }

    public void Flush()
    {
        throw new NotImplementedException();
    }

    public void Write(string v)
    {
        throw new NotImplementedException();
    }

    public static implicit operator Writer(StreamWriter d) => throw new NotImplementedException();
}