using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// <para>
/// Encodes/decodes terms, postings, and proximity data.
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
public abstract class PostingsFormat : NamedSPILoader<PostingsFormat>.INamedSPI
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of postings formats
    /// until needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly NamedSPILoader<PostingsFormat> loader = new NamedSPILoader<PostingsFormat>(typeof(PostingsFormat));
        private Holder()
        {
        }

        internal static NamedSPILoader<PostingsFormat> GetLoader()
        {
            if (loader == null)
            {
                throw new InvalidOperationException("You tried to lookup a PostingsFormat by name before all formats could be initialized. " + "This likely happens if you call PostingsFormat#forName from a PostingsFormat's ctor.");
            }

            return loader;
        }
    }

    /// <summary>
    /// Zero-length <c>PostingsFormat</c> array.
    /// </summary>
    public static readonly PostingsFormat[] Empty = new PostingsFormat[0];
    /// <summary>
    /// Unique name that's used to retrieve this format when reading the index.
    /// </summary>
    private readonly string name;
    /// <summary>
    /// <para>
    /// Creates a new postings format.
    /// </para>
    /// <para>
    /// The provided name will be written into the index segment in some configurations (such as
    /// when using <see cref="Lucene.Codecs.PerField.PerFieldPostingsFormat"/>): in such configurations, for the segment to be read
    /// this class should be registered with Java's SPI mechanism (registered in META-INF/ of your jar
    /// file, etc).
    /// </para>
    /// </summary>
    /// <param name="name">must be all ascii alphanumeric, and less than 128 characters in length.</param>
    protected PostingsFormat(string name)
    {
        // TODO: can we somehow detect name conflicts here?  Two different classes trying to claim the
        // same name?  Otherwise you see confusing errors...
        NamedSPILoader<PostingsFormat>.CheckServiceName(name);
        this.name = name;
    }

    /// <summary>
    /// Returns this posting format's name
    /// </summary>
    public string GetName()
    {
        return name;
    }

    /// <summary>
    /// Writes a new segment
    /// </summary>
    public abstract FieldsConsumer FieldsConsumer(SegmentWriteState state);
    /// <summary>
    /// Reads a segment. NOTE: by the time this call returns, it must hold open any files it will need
    /// to use; else, those files may be deleted. Additionally, required files may be deleted during
    /// the execution of this call before there is a chance to open them. Under these circumstances an
    /// IOException should be thrown by the implementation. IOExceptions are expected and will
    /// automatically cause a retry of the segment opening logic with the newly revised segments.
    /// </summary>
    public abstract FieldsProducer FieldsProducer(SegmentReadState state);
    public override string ToString()
    {
        return "PostingsFormat(name=" + name + ")";
    }

    /// <summary>
    /// looks up a format by name
    /// </summary>
    public static PostingsFormat ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// returns a list of all available format names
    /// </summary>
    public static ISet<string> AvailablePostingsFormats()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// <para>
    /// Reloads the postings format list from the given <see cref="ClassLoader"/>. Changes to the postings
    /// formats are visible after the method ends, all iterators (<see cref="AvailablePostingsFormats()"/>,...) stay consistent.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> Only new postings formats are added, existing ones are never removed or
    /// replaced.
    /// </para>
    /// <para>
    /// <i>This method is expensive and should only be called for discovery of new postings formats
    /// on the given classpath/classloader!</i>
    /// </para>
    /// </summary>
    public static void ReloadPostingsFormats(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }
}
