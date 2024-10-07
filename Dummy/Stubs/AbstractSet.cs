using System.Collections.ObjectModel;

namespace System;
public class AbstractSet<T1>:HashSet<T1>
{
    public void AddAll(IEnumerable<T1> coll)
    {
        throw new NotImplementedException();
    }
}