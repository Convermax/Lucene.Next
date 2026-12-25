using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// <para>
/// Encodes/decodes per-document values.
/// </para>
/// <para>
/// Note, when extending this class, the name (<c>GetName</c>) may written into the index in
/// certain configurations. In order for the segment to be read, the name must resolve to your
/// implementation via <c>ForName(string)</c>. This method uses Java's <see cref="ServiceLoader">Service Provider Interface</see> (SPI) to resolve format names.
/// </para>
/// <para>
/// If you implement your own format, make sure that it has a no-arg constructor so SPI can load
/// it.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="ServiceLoader"/>
public abstract class DocValuesFormat : NamedSPILoader<DocValuesFormat>.INamedSPI
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of doc values formats
    /// until needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly NamedSPILoader<DocValuesFormat> LOADER = new NamedSPILoader<DocValuesFormat>(typeof(DocValuesFormat));
        private Holder()
        {
        }

        internal static NamedSPILoader<DocValuesFormat> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a DocValuesFormat by name before all formats could be initialized. " + "This likely happens if you call DocValuesFormat#forName from a DocValuesFormat's ctor.");
            }

            return LOADER;
        }
    }

    /// <summary>
    /// Unique name that's used to retrieve this format when reading the index.
    /// </summary>
    private readonly string name;
    /// <summary>
    /// <para>
    /// Creates a new docvalues format.
    /// </para>
    /// <para>
    /// The provided name will be written into the index segment in some configurations (such as
    /// when using <c>PerFieldDocValuesFormat</c>): in such configurations, for the segment to be read
    /// this class should be registered with Java's SPI mechanism (registered in META-INF/ of your jar
    /// file, etc).
    /// </para>
    /// </summary>
    /// <param name="name">must be all ascii alphanumeric, and less than 128 characters in length.</param>
    protected DocValuesFormat(string name)
    {
        NamedSPILoader<DocValuesFormat>.CheckServiceName(name);
        this.name = name;
    }

    /// <summary>
    /// Returns a <see cref="DocValuesConsumer"/> to write docvalues to the index.
    /// </summary>
    public abstract DocValuesConsumer FieldsConsumer(SegmentWriteState state);
    /// <summary>
    /// <para>
    /// Returns a <see cref="DocValuesProducer"/> to read docvalues from the index.
    /// </para>
    /// <para>
    /// NOTE: by the time this call returns, it must hold open any files it will need to use; else,
    /// those files may be deleted. Additionally, required files may be deleted during the execution of
    /// this call before there is a chance to open them. Under these circumstances an IOException
    /// should be thrown by the implementation. IOExceptions are expected and will automatically cause
    /// a retry of the segment opening logic with the newly revised segments.
    /// </para>
    /// </summary>
    public abstract DocValuesProducer FieldsProducer(SegmentReadState state);
    public string GetName()
    {
        return name;
    }

    public override string ToString()
    {
        return "DocValuesFormat(name=" + name + ")";
    }

    /// <summary>
    /// looks up a format by name
    /// </summary>
    public static DocValuesFormat ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// returns a list of all available format names
    /// </summary>
    public static ISet<string> AvailableDocValuesFormats()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// <para>
    /// Reloads the DocValues format list from the given <see cref="ClassLoader"/>. Changes to the docvalues
    /// formats are visible after the method ends, all iterators (<see cref="AvailableDocValuesFormats()"/>,...) stay consistent.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> Only new docvalues formats are added, existing ones are never removed or
    /// replaced.
    /// </para>
    /// <para>
    /// <i>This method is expensive and should only be called for discovery of new docvalues
    /// formats on the given classpath/classloader!</i>
    /// </para>
    /// </summary>
    public static void ReloadDocValuesFormats(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }
}
