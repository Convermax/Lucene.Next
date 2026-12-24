namespace J2N;

public class ListUtils
{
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
