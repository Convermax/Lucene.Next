using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Codecs;

/// <summary>
/// Encodes/decodes per-document vector and any associated indexing structures required to support
/// nearest-neighbor search
/// </summary>
public abstract class KnnVectorsFormat : NamedSPILoader<KnnVectorsFormat>.INamedSPI
{
    /// <summary>
    /// The maximum number of vector dimensions
    /// </summary>
    public static readonly int DEFAULT_MAX_DIMENSIONS = 1024;
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of doc values formats
    /// until needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly NamedSPILoader<KnnVectorsFormat> LOADER = new NamedSPILoader<KnnVectorsFormat>(typeof(KnnVectorsFormat));
        private Holder()
        {
        }

        internal static NamedSPILoader<KnnVectorsFormat> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a KnnVectorsFormat name before all formats could be initialized. " + "This likely happens if you call KnnVectorsFormat#forName from a KnnVectorsFormat's ctor.");
            }

            return LOADER;
        }
    }

    private readonly string name;
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected KnnVectorsFormat(string name)
    {
        NamedSPILoader<KnnVectorsFormat>.CheckServiceName(name);
        this.name = name;
    }

    public virtual string GetName()
    {
        return name;
    }

    /// <summary>
    /// <para>
    /// Reloads the KnnVectorsFormat list from the given <see cref="ClassLoader"/>.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> Only new KnnVectorsFormat are added, existing ones are never removed or
    /// replaced.
    /// </para>
    /// <para>
    /// <i>This method is expensive and should only be called for discovery of new KnnVectorsFormat
    /// on the given classpath/classloader!</i>
    /// </para>
    /// </summary>
    public static void ReloadKnnVectorsFormat(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }

    /// <summary>
    /// looks up a format by name
    /// </summary>
    public static KnnVectorsFormat ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// returns a list of all available format names
    /// </summary>
    public static ISet<string> AvailableKnnVectorsFormats()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// Returns a <see cref="KnnVectorsWriter"/> to write the vectors to the index.
    /// </summary>
    public abstract KnnVectorsWriter FieldsWriter(SegmentWriteState state);
    /// <summary>
    /// Returns a <see cref="KnnVectorsReader"/> to read the vectors from the index.
    /// </summary>
    public abstract KnnVectorsReader FieldsReader(SegmentReadState state);
    /// <summary>
    /// <para>
    /// Returns the maximum number of vector dimensions supported by this codec for the given field
    /// name
    /// </para>
    /// <para>
    /// Codecs implement this method to specify the maximum number of dimensions they support.
    /// </para>
    /// </summary>
    /// <param name="fieldName">the field name</param>
    /// <returns>the maximum number of vector dimensions.</returns>
    public abstract int GetMaxDimensions(string fieldName);
    /// <summary>
    /// EMPTY throws an exception when written. It acts as a sentinel indicating a Codec that does not
    /// support vectors.
    /// </summary>
    public static readonly KnnVectorsFormat EMPTY = new AnonymousKnnVectorsFormat("EMPTY");
    private sealed class AnonymousKnnVectorsReader : KnnVectorsReader
    {
        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            throw new NotSupportedException();
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            throw new NotSupportedException();
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override void Search(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            throw new NotSupportedException();
        }

        public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
        {
            return Map.Of<string, long>();
        }

        public override int GetVectorCount(FieldInfo fieldInfo)
        {
            throw new NotSupportedException();
        }

        public override void Dispose()
        {
        }
    }

    private sealed class AnonymousKnnVectorsFormat : KnnVectorsFormat
    {
        public AnonymousKnnVectorsFormat(string arg) : base(arg)
        {
        }

        public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            throw new NotSupportedException("Attempt to write EMPTY vector values");
        }

        public override KnnVectorsReader FieldsReader(SegmentReadState state)
        {
            return new AnonymousKnnVectorsReader();
        }

        public override int GetMaxDimensions(string fieldName)
        {
            return 0;
        }
    }
}
