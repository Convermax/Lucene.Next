using System.Collections;

namespace System;
public class DirectoryStream<T1> :IEnumerable<T1>, IDisposable
{
    public void Dispose()
    {
        throw new NotImplementedException();
    }

    public IEnumerator<T1> GetEnumerator()
    {
        throw new NotImplementedException();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        throw new NotImplementedException();
    }
}