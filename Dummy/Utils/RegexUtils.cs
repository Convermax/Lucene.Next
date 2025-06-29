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
    public static Matcher Matcher(this Regex regex,string val)
    {
        return new Matcher(regex, val);
    }
    public static Matcher Matcher(this Regex regex, StringBuilder val)
    {
        return new Matcher(regex, val.ToString());
    }
    public static Matcher Matcher(this Regex regex, ICharSequence val)
    {
        return new Matcher(regex, val.ToString());
    }
    public static bool Matches(this string val, string regex)
    {
        return new Regex(regex).IsMatch(val);
    }
    public static bool Matches(this string regex, ICharSequence val)
    {
        return new Regex(regex).IsMatch(val.ToString());
    }
    public static string Pattern(this Regex regex)
    {
        throw new NotImplementedException();
    }
}
