using Lucene.Search;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Reads/Writes a named SortField from a segment info file, used to record index sorts
/// </summary>
public abstract class SortFieldProvider : NamedSPILoader<SortFieldProvider>.INamedSPI
{
    private class Holder
    {
        private static readonly NamedSPILoader<SortFieldProvider> loader = new NamedSPILoader<SortFieldProvider>(typeof(SortFieldProvider));
        internal static NamedSPILoader<SortFieldProvider> GetLoader()
        {
            if (loader == null)
            {
                throw new InvalidOperationException("You tried to lookup a SortFieldProvider by name before all SortFieldProviders could be initialized. " + "This likely happens if you call SortFieldProvider#forName from a SortFieldProviders's ctor.");
            }

            return loader;
        }
    }

    /// <summary>
    /// Looks up a SortFieldProvider by name
    /// </summary>
    public static SortFieldProvider ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// Lists all available SortFieldProviders
    /// </summary>
    public static ISet<string> AvailableSortFieldProviders()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// <para>
    /// Reloads the SortFieldProvider list from the given <see cref="ClassLoader"/>. Changes to the list are
    /// visible after the method ends, all iterators (<see cref="AvailableSortFieldProviders()"/> ()},...)
    /// stay consistent.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> Only new SortFieldProviders are added, existing ones are never removed or
    /// replaced.
    /// </para>
    /// <para>
    /// <i>This method is expensive and should only be called for discovery of new
    /// SortFieldProviders on the given classpath/classloader!</i>
    /// </para>
    /// </summary>
    public static void ReloadSortFieldProviders(ClassLoader classLoader)
    {
        Holder.GetLoader().Reload(classLoader);
    }

    /// <summary>
    /// Writes a SortField to a DataOutput
    /// </summary>
    public static void Write(SortField sf, DataOutput output)
    {
        IIndexSorter sorter = sf.GetIndexSorter();
        if (sorter == null)
        {
            throw new ArgumentException("Cannot serialize sort field " + sf);
        }

        SortFieldProvider provider = SortFieldProvider.ForName(sorter.GetProviderName());
        provider.WriteSortField(sf, output);
    }

    /// <summary>
    /// The name this SortFieldProvider is registered under
    /// </summary>
    protected readonly string name;
    /// <summary>
    /// <para>
    /// Creates a new SortFieldProvider.
    /// </para>
    /// <para>
    /// The provided name will be written into the index segment: in order to for the segment to be
    /// read this class should be registered with Java's SPI mechanism (registered in META-INF/ of your
    /// jar file, etc).
    /// </para>
    /// </summary>
    /// <param name="name">must be all ascii alphanumeric, and less than 128 characters in length.</param>
    protected SortFieldProvider(string name)
    {
        this.name = name;
    }

    public virtual string GetName()
    {
        return name;
    }

    /// <summary>
    /// Reads a SortField from serialized bytes
    /// </summary>
    public abstract SortField ReadSortField(DataInput @in);
    /// <summary>
    /// <para>
    /// Writes a SortField to a DataOutput
    /// </para>
    /// <para>
    /// This is used to record index sort information in segment headers
    /// </para>
    /// </summary>
    public abstract void WriteSortField(SortField sf, DataOutput @out);
}
