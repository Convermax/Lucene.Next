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
    public static void AssertThat<T, U>(T v, Matcher<U> value) where T : U
    {
        Assert.True(value.Matches(v));
    }
    public static void AssertThat<T>(IEnumerable<T> v, Matcher<T> value)
    {
        Assert.True(v.Any(value.Matches));
    }
    public static void AssertThat<T, U>(string description, T v, Matcher<U> value) where T : U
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
        public static Matcher<IEnumerable> Empty()
        {
            return new Matcher<IEnumerable>(v => v != null && !v.GetEnumerator().MoveNext());
        }
        public static Matcher<IEnumerable<object>> HasItem(object item)
        {
            return new Matcher<IEnumerable<object>>(v => v != null && v.Contains(item));
        }
        public static Matcher<IEnumerable<T>> HasItems<T>(params T[] items)
        {
            return new Matcher<IEnumerable<T>>(v => v != null && items.All(v.Contains));
        }
        public static Matcher<IEnumerable> HasSize(int size)
        {
            return new Matcher<IEnumerable>(v => v != null && (v is ICollection c ? c.Count : v.Cast<object>().Count()) == size);
        }
        public static Matcher<object?> NotNullValue()
        {
            return new Matcher<object?>(v => v is not null);
        }
        public static Matcher<Array> EmptyArray()
        {
            return new Matcher<Array>(arr => arr != null && arr.Length == 0);
        }
        public static Matcher<T[]> ArrayContainingInAnyOrder<T>(params T[] items)
        {
            return new Matcher<T[]>(arr =>
            {
                var rest = items.ToList();
                return arr != null && arr.Length == rest.Count && arr.All(rest.Remove);
            });
        }
        public static Matcher<string> MatchesRegex(string pattern)
        {
            return new Matcher<string>(s => s != null && System.Text.RegularExpressions.Regex.IsMatch(s, $"^(?:{pattern})$"));
        }
        public static Matcher<T> Either<T>(Matcher<T> matcher)
        {
            return matcher;
        }
        public static Matcher<object?> NullValue()
        {
            return new Matcher<object?>(v => v is null);
        }
        public static Matcher<T> NullValue<T>()
        {
            return new Matcher<T>(v => v is null);
        }
        public static Matcher<T> SameInstance<T>(T expected) where T : class
        {
            return new Matcher<T>(v => ReferenceEquals(v, expected));
        }
        public static Matcher<T[]> ArrayContaining<T>(params T[] items)
        {
            return new Matcher<T[]>(arr => arr != null && arr.SequenceEqual(items));
        }
        public static Matcher<T[]> ArrayContaining<T>(params Matcher<T>[] matchers)
        {
            return new Matcher<T[]>(arr => arr != null && arr.Length == matchers.Length && arr.Zip(matchers, (v, m) => m.Matches(v)).All(b => b));
        }
        public static Matcher<object> HasToString(string expected)
        {
            return new Matcher<object>(v => v?.ToString() == expected);
        }
        public static Matcher<object> HasToString(Matcher<string> matcher)
        {
            return new Matcher<object>(v => matcher.Matches(v?.ToString() ?? string.Empty));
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
            return new Matcher<T>(v => val.Any(subv => subv.Matches(v)));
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
        public static Matcher<int> GreaterThan(int val)
        {
            return new Matcher<int>(v => v > val);
        }
        public static Matcher<float> GreaterThan(float val)
        {
            return new Matcher<float>(v => v > val);
        }
        public static Matcher<double> GreaterThan(double val)
        {
            return new Matcher<double>(v => v > val);
        }
        public static Matcher<int> GreaterThanOrEqualTo(int val)
        {
            return new Matcher<int>(v => v >= val);
        }
        public static Matcher<long> GreaterThanOrEqualTo(long val)
        {
            return new Matcher<long>(v => v >= val);
        }
        public static Matcher<float> GreaterThanOrEqualTo(float val)
        {
            return new Matcher<float>(v => v >= val);
        }
        public static Matcher<double> GreaterThanOrEqualTo(double val)
        {
            return new Matcher<double>(v => v >= val);
        }
        public static Matcher<int> LessThan(int val)
        {
            return new Matcher<int>(v => v < val);
        }
        public static Matcher<long> LessThan(long val)
        {
            return new Matcher<long>(v => v < val);
        }
        public static Matcher<float> LessThan(float val)
        {
            return new Matcher<float>(v => v < val);
        }
        public static Matcher<double> LessThan(double val)
        {
            return new Matcher<double>(v => v < val);
        }
        public static Matcher<long> LessThanOrEqualTo(long val)
        {
            return new Matcher<long>(v => v <= val);
        }
        public static Matcher<int> LessThanOrEqualTo(int val)
        {
            return new Matcher<int>(v => v <= val);
        }
        public static Matcher<float> LessThanOrEqualTo(float val)
        {
            return new Matcher<float>(v => v <= val);
        }
        public static Matcher<double> LessThanOrEqualTo(double val)
        {
            return new Matcher<double>(v => v <= val);
        }
        public static Matcher<Array> ArrayWithSize(int size)
        {
            return new Matcher<Array>(arr => arr != null && arr.Length == size);
        }
        public static Matcher<T[]> ArrayWithSize<T>(int size)
        {
            return new Matcher<T[]>(arr => arr != null && arr.Length == size);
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
        public static Matcher<T[]> HasItemInArray<T>(T val)
        {
            return new Matcher<T[]>(arr => arr != null && arr.Contains(val));
        }
        public static Matcher<T[]> HasItemInArray<T>(Matcher<T> matcher)
        {
            return new Matcher<T[]>(arr => arr != null && arr.Any(matcher.Matches));
        }
        public static Matcher<string> EmptyString()
        {
            return new Matcher<string>(v => v != null && v.Length == 0);
        }

        public static Matcher<IEnumerable<T>> ContainsInAnyOrder<T>(params T[] args)
        {
            return new Matcher<IEnumerable<T>>(v => v != null && ArrayContainingInAnyOrder(args).Matches(v.ToArray()));
        }
        public static Matcher<IEnumerable<T>> EveryItem<T>(Matcher<T> matcher)
        {
            return new Matcher<IEnumerable<T>>(v => v != null && v.All(matcher.Matches));
        }
    }
}
