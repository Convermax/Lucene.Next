using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class Map
{
    public static IDictionary<TK, TV> CopyOf<TK,TV>(IDictionary<TK, TV> args)
    {
        return args.ToFrozenDictionary();
    }

    public static Dictionary<TK, TV> Of<TK, TV>()
    {
        return new Dictionary<TK, TV>();
    }

    public static Dictionary<TK, TV> Of<TK, TV>(TK key, TV value)
    {
        return new Dictionary<TK, TV> { { key, value } };
    }
    public static Dictionary<TK, TV> Of<TK, TV>(TK key, TV value, TK key2, TV value2)
    {
        return new Dictionary<TK, TV> { { key, value }, { key2, value2 } };
    }
    public static Dictionary<TK, TV> Of<TK, TV>(TK key, TV value, TK key2, TV value2, TK key3, TV value3)
    {
        return new Dictionary<TK, TV> { { key, value }, { key2, value2 }, { key3, value3 } };
    }
    public static Dictionary<TK, TV> Of<TK, TV>(TK key, TV value, TK key2, TV value2, TK key3, TV value3, TK key4, TV value4)
    {
        return new Dictionary<TK, TV> { { key, value }, { key2, value2 }, { key3, value3 }, { key4, value4 } };
    }
    public class Entry
    {
        public static IComparer<KeyValuePair<TK, TV>> ComparingByKey<TK,TV>()
            where TK: IComparable<TK>
        {
            var order = Comparator.NaturalOrder<TK>();
            return WrapperUtils.Create((KeyValuePair<TK, TV> l, KeyValuePair<TK, TV> r) => order.Compare(l.Key, r.Key));
        }
        public static IComparer<KeyValuePair<TK, TV>> ComparingByKey<TK, TV>(IComparer<TK> comparer)
        {
            return WrapperUtils.Create((KeyValuePair<TK, TV> l, KeyValuePair<TK, TV> r) => comparer.Compare(l.Key, r.Key));
        }
        public static IComparer<KeyValuePair<TK, TV>> ComparingByValue<TK, TV>()
            where TV : IComparable<TV>
        {
            var order = Comparator.NaturalOrder<TV>();
            return WrapperUtils.Create((KeyValuePair<TK, TV> l, KeyValuePair<TK, TV> r) => order.Compare(l.Value, r.Value));
        }
    }
}
