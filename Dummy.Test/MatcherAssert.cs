using J2N;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace System;

public class MatcherAssert
{
    public static void AssertThat<T>(T v, Matcher<T> value)
    {
        Assert.True(value.Matches(v));
    }
    public static void AssertThat<T>(IEnumerable<T> v, Matcher<T> value)
    {
        Assert.True(v.Any(value.Matches));
    }
    public static void AssertThat<T>(string description, T v, Matcher<T> value)
    {
        Assert.True(value.Matches(v), description);
    }

    public static class Matchers
    {
        public static Matcher<T> Is<T>(T val)
            where T:IComparable<T>
        {
            return new Matcher<T>(v => v.CompareTo(val) == 0);
        }
        public static Matcher<HashSet<T>> Is<T>(HashSet<T> val)
        {
            return new Matcher<HashSet<T>>(v => Enumerable.SequenceEqual(v, val));
        }
        public static Matcher<T> Empty<T, K>()
            where T: IEnumerable<K>
        {
            return new Matcher<T>(v => v.Count()==0);
        }
        public static Matcher<T> Is<T>(Matcher<T> val)
        {
            return val;
        }
        public static Matcher<T> Not<T>(Matcher<T> val)
        {
            return new Matcher<T>(v => !val.Matches(v));
        }
        public static Matcher<T> AnyOf<T>(params Matcher<T>[] val)
        {
            return new Matcher<T>(v => !val.Any(subv=> subv.Matches(v)));
        }
        public static Matcher<string> ContainsString(string val)
        {
            return new Matcher<String>(v => v.Contains(val));
        }
        public static Matcher<string> Contains(string val)
        {
            return new Matcher<String>(v => v.Contains(val));
        }
        public static Matcher<string> StartsWith(string val)
        {
            return new Matcher<String>(v => v.StartsWith(val));
        }
        public static Matcher<int> GreaterThanOrEqualTo(int val)
        {
            return new Matcher<int>(v => v >= val);
        }
        public static Matcher<int> LessThan(int val)
        {
            return new Matcher<int>(v => v < val);
        }
        public static Matcher<long> LessThan(long val)
        {
            return new Matcher<long>(v => v < val);
        }
        public static Matcher<long> GreaterThan(long val)
        {
            return new Matcher<long>(v => v > val);
        }
        public static Matcher<HashSet<T>> EqualTo<T>(HashSet<T> val)
            where T : IComparable<T>
        {
            return new Matcher<HashSet<T>>(v => v.SetEquals(val));
        }
        public static Matcher<T> EqualTo<T>(T val)
            where T : class
        {
            return new Matcher<T>(v => v.Equals(val));
        }
        public static Matcher<T> EqualTo<T>(IComparable<T> val)
        {
            return new Matcher<T>(v => val.CompareTo(v) == 0);
        }
        public static Matcher<T> OneOf<T>(params T[] val)
        {
            return new Matcher<T>(v => val.Count(subv => EqualityComparer<T>.Default.Equals(subv, v)) == 1);
        }
        public static Matcher<object> InstanceOf(Type type)
        {
            return new Matcher<object>(v => type.IsInstance(v));
        }
        public static string EmptyString()
        {
            throw new NotImplementedException();
        }

        public static Matcher<List<T>> ContainsInAnyOrder<T>(params T[] args)
        {
            return new Matcher<List<T>>(v => Enumerable.SequenceEqual(v.Order(), args.Order()));
        }
    }
}
