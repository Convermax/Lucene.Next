using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class MatcherAssert
{
    public static void AssertThat<T>(T v, Func<T, bool> value)
    {
        throw new NotImplementedException();
    }

    public static class AssertMethods
    {
        public static Func<T, bool> Is<T>(T val)
        {
            throw new NotImplementedException();
        }
        public static Func<string, bool> ContainsString(string val)
        {
            throw new NotImplementedException();
        }
        public static string EmptyString()
        {
            throw new NotImplementedException();
        }
    }
}
