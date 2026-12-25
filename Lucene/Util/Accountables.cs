using System.Text;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Helper methods for constructing nested resource descriptions and debugging RAM usage.
/// </para>
/// <para>
/// <c>toString(Accountable</c>} can be used to quickly debug the nested structure of any
/// Accountable.
/// </para>
/// <para>
/// The <c>namedAccountable</c> and <c>namedAccountables</c> methods return type-safe,
/// point-in-time snapshots of the provided resources.
/// </para>
/// </summary>
public class Accountables
{
    private Accountables()
    {
    }

    /// <summary>
    /// Returns a String description of an Accountable and any nested resources. This is intended for
    /// development and debugging.
    /// </summary>
    public static string ToString(IAccountable a)
    {
        StringBuilder sb = new StringBuilder();
        ToString(sb, a, 0);
        return sb.ToString();
    }

    private static StringBuilder ToString(StringBuilder dest, IAccountable a, int depth)
    {
        for (int i = 1; i < depth; i++)
        {
            dest.Append("    ");
        }

        if (depth > 0)
        {
            dest.Append("|-- ");
        }

        dest.Append(a.ToString());
        dest.Append(": ");
        dest.Append(RamUsageEstimator.HumanReadableUnits(a.RamBytesUsed()));
        dest.Append(JavaSystem.LineSeparator());
        foreach (IAccountable child in a.GetChildResources())
        {
            ToString(dest, child, depth + 1);
        }

        return dest;
    }

    /// <summary>
    /// <para>
    /// Augments an existing accountable with the provided description.
    /// </para>
    /// <para>
    /// The resource description is constructed in this format: <c>description [toString()]</c>
    /// </para>
    /// <para>
    /// This is a point-in-time type safe view: consumers will not be able to cast or manipulate the
    /// resource in any way.
    /// </para>
    /// </summary>
    public static IAccountable NamedAccountable(string description, IAccountable @in)
    {
        return NamedAccountable(description + " [" + @in + "]", @in.GetChildResources(), @in.RamBytesUsed());
    }

    /// <summary>
    /// Returns an accountable with the provided description and bytes.
    /// </summary>
    public static IAccountable NamedAccountable(string description, long bytes)
    {
        return NamedAccountable(description, Collections.EmptyList<IAccountable>(), bytes);
    }

    /// <summary>
    /// <para>
    /// Converts a map of resources to a collection.
    /// </para>
    /// <para>
    /// The resource descriptions are constructed in this format: <c>prefix 'key' [toString()]</c>
    /// </para>
    /// <para>
    /// This is a point-in-time type safe view: consumers will not be able to cast or manipulate the
    /// resources in any way.
    /// </para>
    /// </summary>
    public static ICollection<IAccountable> NamedAccountables<T, TV>(string prefix, IReadOnlyDictionary<T, TV> @in)
        where TV : IAccountable
    {
        IList<IAccountable> resources = new List<IAccountable>(@in.Count);
        foreach (KeyValuePair<T, TV> kv in @in.EntrySet())
        {
            resources.Add(NamedAccountable(prefix + " '" + kv.GetKey() + "'", kv.GetValue()));
        }

        resources.Sort(Comparator.Comparing<IAccountable, string>(v => v.ToString()));
        return Collections.UnmodifiableList(resources);
    }

    /// <summary>
    /// <para>
    /// Returns an accountable with the provided description, children and bytes.
    /// </para>
    /// <para>
    /// The resource descriptions are constructed in this format: <c>description [toString()]</c>
    /// </para>
    /// <para>
    /// This is a point-in-time type safe view: consumers will not be able to cast or manipulate the
    /// resources in any way, provided that the passed in children Accountables (and all their
    /// descendants) were created with one of the namedAccountable functions.
    /// </para>
    /// </summary>
    public static IAccountable NamedAccountable(string description, ICollection<IAccountable> children, long bytes)
    {
        return new AnonymousAccountable(bytes, children, description);
    }

    private sealed class AnonymousAccountable : IAccountable
    {
        public long RamBytesUsed()
        {
            return bytes;
        }

        public ICollection<IAccountable> GetChildResources()
        {
            return children;
        }

        public override string ToString()
        {
            return description;
        }

        private readonly long bytes;
        private readonly ICollection<IAccountable> children;
        private readonly string description;
        public AnonymousAccountable(long bytes, ICollection<IAccountable> children, string description)
        {
            this.bytes = bytes;
            this.children = children;
            this.description = description;
        }
    }
}
