namespace Lucene.Support;

public static class ListUtils
{
    public static int BinarySearch<T>(this IList<T> list, T value, IComparer<T>? comparer = null)
    {
        comparer ??= Comparator.Natural<T>();
        int low = 0, high = list.Count - 1;
        while (low <= high)
        {
            int middle = (int)((uint)(low + high) >> 1), order = comparer.Compare(list[middle], value);
            if (order == 0)
                return middle;
            if (order < 0)
                low = middle + 1;
            else
                high = middle - 1;
        }

        return ~low;
    }

    public static List<T> CopyOf<T>(IEnumerable<T> dwpts)
    {
        return dwpts.ToList();
    }

    public static List<T> Of<T>(params T[] args)
    {
        return new List<T>(args);
    }

    /// <summary>Java's List.of() without a type, which only an assert can do something with here.</summary>
    public static Nothing Of()
    {
        return Nothing.INSTANCE;
    }

    public sealed class Nothing
    {
        internal static readonly Nothing INSTANCE = new Nothing();
    }
}
