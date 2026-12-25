using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// <para>
/// Encodes/decodes an inverted index segment.
/// </para>
/// <para>
/// Note, when extending this class, the name (<c>GetName</c>) is written into the index. In
/// order for the segment to be read, the name must resolve to your implementation via <c>ForName(string)</c>. This method uses Java's <see cref="ServiceLoader">Service Provider Interface</see> (SPI)
/// to resolve codec names.
/// </para>
/// <para>
/// If you implement your own codec, make sure that it has a no-arg constructor so SPI can load
/// it.
/// </para>
/// </summary>
/// <seealso cref="ServiceLoader"/>
public abstract class Codec : NamedSPILoader<Codec>.INamedSPI
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of default codecs and
    /// available codecs until needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly NamedSPILoader<Codec> LOADER = new NamedSPILoader<Codec>(typeof(Codec));
        private Holder()
        {
        }

        internal static NamedSPILoader<Codec> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a Codec by name before all Codecs could be initialized. " + "This likely happens if you call Codec#forName from a Codec's ctor.");
            }

            return LOADER;
        }

        internal static Codec defaultCodec = LOADER.Lookup("Lucene104");
    }

    private readonly string name;
    /// <summary>
    /// <para>
    /// Creates a new codec.
    /// </para>
    /// <para>
    /// The provided name will be written into the index segment: in order to for the segment to be
    /// read this class should be registered with Java's SPI mechanism (registered in META-INF/ of your
    /// jar file, etc).
    /// </para>
    /// </summary>
    /// <param name="name">must be all ascii alphanumeric, and less than 128 characters in length.</param>
    protected Codec(string name)
    {
        NamedSPILoader<Codec>.CheckServiceName(name);
        this.name = name;
    }

    /// <summary>
    /// Returns this codec's name
    /// </summary>
    public string GetName()
    {
        return name;
    }

    /// <summary>
    /// Encodes/decodes postings
    /// </summary>
    public abstract PostingsFormat PostingsFormat();
    /// <summary>
    /// Encodes/decodes docvalues
    /// </summary>
    public abstract DocValuesFormat DocValuesFormat();
    /// <summary>
    /// Encodes/decodes stored fields
    /// </summary>
    public abstract StoredFieldsFormat StoredFieldsFormat();
    /// <summary>
    /// Encodes/decodes term vectors
    /// </summary>
    public abstract TermVectorsFormat TermVectorsFormat();
    /// <summary>
    /// Encodes/decodes field infos file
    /// </summary>
    public abstract FieldInfosFormat FieldInfosFormat();
    /// <summary>
    /// Encodes/decodes segment info file
    /// </summary>
    public abstract SegmentInfoFormat SegmentInfoFormat();
    /// <summary>
    /// Encodes/decodes document normalization values
    /// </summary>
    public abstract NormsFormat NormsFormat();
    /// <summary>
    /// Encodes/decodes live docs
    /// </summary>
    public abstract LiveDocsFormat LiveDocsFormat();
    /// <summary>
    /// Encodes/decodes compound files
    /// </summary>
    public abstract CompoundFormat CompoundFormat();
    /// <summary>
    /// Encodes/decodes points index
    /// </summary>
    public abstract PointsFormat PointsFormat();
    /// <summary>
    /// Encodes/decodes numeric vector fields
    /// </summary>
    public abstract KnnVectorsFormat KnnVectorsFormat();
    /// <summary>
    /// looks up a codec by name
    /// </summary>
    public static Codec ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// returns a list of all available codec names
    /// </summary>
    public static ISet<string> AvailableCodecs()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// <para>
    /// Reloads the codec list from the given <see cref="ClassLoader"/>. Changes to the codecs are visible
    /// after the method ends, all iterators (<see cref="AvailableCodecs()"/>,...) stay consistent.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> Only new codecs are added, existing ones are never removed or replaced.
    /// </para>
    /// <para>
    /// <i>This method is expensive and should only be called for discovery of new codecs on the
    /// given classpath/classloader!</i>
    /// </para>
    /// </summary>
    public static void ReloadCodecs(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }

    /// <summary>
    /// expert: returns the default codec used for newly created <see cref="Lucene.Index.IndexWriterConfig"/>s.
    /// </summary>
    public static Codec GetDefault()
    {
        if (Holder.defaultCodec == null)
        {
            throw new InvalidOperationException("You tried to lookup the default Codec before all Codecs could be initialized. " + "This likely happens if you try to get it from a Codec's ctor.");
        }

        return Holder.defaultCodec;
    }

    /// <summary>
    /// expert: sets the default codec used for newly created <see cref="Lucene.Index.IndexWriterConfig"/>s.
    /// </summary>
    public static void SetDefault(Codec codec)
    {
        Holder.defaultCodec = Objects.RequireNonNull(codec);
    }

    /// <summary>
    /// returns the codec's name. Subclasses can override to provide more detail (such as parameters).
    /// </summary>
    public override string ToString()
    {
        return name;
    }
}
