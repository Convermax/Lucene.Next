using System.Collections.ObjectModel;
using Xunit.Internal;

namespace System;
public class AbstractSet<T1>:HashSet<T1>
{
    public void AddAll(IEnumerable<T1> coll)
    {
        this.AddRange(coll);
    }
}