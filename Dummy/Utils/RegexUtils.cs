using J2N.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace J2N;

public static class RegexUtils
{
    public static Matcher Matcher(this Regex regex,string val)
    {
        return new Matcher(regex, val);
    }
    public static Matcher Matcher(this Regex regex, StringBuilder val)
    {
        return new Matcher(regex, val);
    }
    public static Matcher Matcher(this Regex regex, ICharSequence val)
    {
        return new Matcher(regex, val);
    }
    public static bool Matches(this string val, string regex)
    {
        return new Matcher(new Regex(regex), val).Matches();
    }
    public static bool Matches(this string regex, ICharSequence val)
    {
        return new Matcher(new Regex(regex), val).Matches();
    }
    public static string Pattern(this Regex regex)
    {
        return regex.ToString();
    }
}
