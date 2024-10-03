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

    public static Func<Dictionary<TK,TV>> ToMap<TK,TV>(object value1, Func<object, object> value2)
    {
        throw new NotImplementedException();
    }

    public static Func<T, T, HashSet<T>> ToSet<T>()
    {
        throw new NotImplementedException();
    }
}
