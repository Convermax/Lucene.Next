using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class MatcherAssert
{
    public static void AssertThat<T>(T v, Matcher<T> value)
    {
        throw new NotImplementedException();
    }
    public static void AssertThat<T>(IEnumerable<T> v, Matcher<T> value)
    {
        throw new NotImplementedException();
    }
    public static void AssertThat<T>(string description, T v, Matcher<T> value)
    {
        throw new NotImplementedException();
    }

    public static class Matchers
    {
        public static Matcher<T> Is<T>(T val)
        {
            throw new NotImplementedException();
        }
        public static T Empty<T>()
        {
            throw new NotImplementedException();
        }
        public static Matcher<T> Is<T>(Matcher<T> val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<T> Not<T>(Matcher<T> val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<T> AnyOf<T>(params Matcher<T>[] val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<string> ContainsString(string val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<string> Contains(string val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<string> StartsWith(string val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<int> GreaterThanOrEqualTo(int val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<T> LessThan<T>(T val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<T> GreaterThan<T>(T val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<T> EqualTo<T>(T val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<T> OneOf<T>(params T[] val)
        {
            throw new NotImplementedException();
        }
        public static Matcher<object> InstanceOf(Type type)
        {
            throw new NotImplementedException();
        }
        public static string EmptyString()
        {
            throw new NotImplementedException();
        }

        public static Matcher<List<T>> ContainsInAnyOrder<T>(params T[] args)
        {
            throw new NotImplementedException();
        }
    }
}
