using J2N.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace System;

public static class RegexUtils
{
    public static Matcher<string> Matcher(this Regex regex,string val)
    {
        throw new NotImplementedException();
    }
    public static bool Matches(this string val, string regex)
    {
        throw new NotImplementedException();
    }
    public static bool Matches(this string val, ICharSequence regex)
    {
        throw new NotImplementedException();
    }
    public static string Pattern(this Regex regex)
    {
        throw new NotImplementedException();
    }
}
