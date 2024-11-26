using J2N.IO;
using J2N.Threading.Atomic;
using Org.Apache.Lucene.Util;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class Collectors
{
    public static Func<string, string,string> Joining(params string[] vals)
    {
        throw new NotImplementedException();
    }

    public static Func<ByteBuffer, ByteBuffer, List<ByteBuffer>> ToCollection(object value)
    {
        throw new NotImplementedException();
    }

    public static Func<T, T, List<T>> ToList<T>()
    {
        throw new NotImplementedException();
    }

    public static Func<TIn, TIn, Dictionary<TK,TV>> ToMap<TIn, TK,TV>(Func<TIn,TK> value1, Func<TIn, TV> value2)
    {
        throw new NotImplementedException();
    }

    public static Func<T, T, HashSet<T>> ToSet<T>()
    {
        throw new NotImplementedException();
    }
}
