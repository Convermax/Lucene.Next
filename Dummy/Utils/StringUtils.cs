using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class StringUtils
{
    public static bool EqualsIgnoreCase(this string left, string right)
    {
        return String.Equals(left, right, StringComparison.InvariantCultureIgnoreCase);
    }
    public static string ReplaceAll(this string str, string before, string after)
    {
        return str.Replace(before, after);
    }
    public static string ToLowerCase(this string str, IFormatProvider format)
    {
        throw new NotImplementedException();
    }
    public static string ToUpperCase(this string str, IFormatProvider format)
    {
        throw new NotImplementedException();
    }
    public static bool IsEmpty(this string list)
    {
        return list.Length == 0;
    }
    public static IEnumerable<int> CodePoints(this string str)
    {
        throw new NotImplementedException();
    }
}
