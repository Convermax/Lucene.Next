using Lucene.Codecs;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A <c>FilterCodecReader</c> contains another CodecReader, which it uses as its basic source
/// of data, possibly transforming the data along the way or providing additional functionality.
/// </para>
/// <para>
/// <b>NOTE</b>: If this <see cref="FilterCodecReader"/> does not change the content the contained
/// reader, you could consider delegating calls to <c>GetCoreCacheHelper()</c> and <c>GetReaderCacheHelper()</c>.
/// </para>
/// </summary>
public abstract class FilterCodecReader : CodecReader
{
    /// <summary>
    /// Get the wrapped instance by <c>reader</c> as long as this reader is an instance of <see cref="FilterCodecReader"/>.
    /// </summary>
    public static CodecReader Unwrap(CodecReader reader)
    {
        while (reader is FilterCodecReader fcr)
        {
            reader = fcr.GetDelegate();
        }

        return reader;
    }

    /// <summary>
    /// The underlying CodecReader instance.
    /// </summary>
    protected readonly CodecReader @in;
    /// <summary>
    /// Creates a new FilterCodecReader.
    /// </summary>
    /// <param name = "in">the underlying CodecReader instance.</param>
    public FilterCodecReader(CodecReader @in)
    {
        this.@in = Objects.RequireNonNull(@in);
    }

    public override StoredFieldsReader GetFieldsReader()
    {
        return @in.GetFieldsReader();
    }

    public override TermVectorsReader GetTermVectorsReader()
    {
        return @in.GetTermVectorsReader();
    }

    public override NormsProducer GetNormsReader()
    {
        return @in.GetNormsReader();
    }

    public override DocValuesProducer GetDocValuesReader()
    {
        return @in.GetDocValuesReader();
    }

    public override FieldsProducer GetPostingsReader()
    {
        return @in.GetPostingsReader();
    }

    public override IBits GetLiveDocs()
    {
        return @in.GetLiveDocs();
    }

    public override FieldInfos GetFieldInfos()
    {
        return @in.GetFieldInfos();
    }

    public override PointsReader GetPointsReader()
    {
        return @in.GetPointsReader();
    }

    public override KnnVectorsReader GetVectorReader()
    {
        return @in.GetVectorReader();
    }

    public override int NumDocs()
    {
        return @in.NumDocs();
    }

    public override int MaxDoc()
    {
        return @in.MaxDoc();
    }

    public override LeafMetaData GetMetaData()
    {
        return @in.GetMetaData();
    }

    protected internal override void DoClose()
    {
        @in.DoClose();
    }

    public override void CheckIntegrity()
    {
        @in.CheckIntegrity();
    }

    internal override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        @in.CheckIntegrity(merge);
    }

    /// <summary>
    /// Returns the wrapped <see cref="CodecReader"/>.
    /// </summary>
    public virtual CodecReader GetDelegate()
    {
        return @in;
    }

    /// <summary>
    /// Returns a filtered codec reader with the given live docs and numDocs.
    /// </summary>
    internal static FilterCodecReader WrapLiveDocs(CodecReader reader, IBits liveDocs, int numDocs)
    {
        return new AnonymousFilterCodecReader(reader, liveDocs, numDocs);
    }

    private sealed class AnonymousFilterCodecReader : FilterCodecReader
    {
        public override ICacheHelper GetCoreCacheHelper()
        {
            return reader.GetCoreCacheHelper();
        }

        public override ICacheHelper GetReaderCacheHelper()
        {
            // we are altering live docs
            return null;
        }

        public override IBits GetLiveDocs()
        {
            return liveDocs;
        }

        public override int NumDocs()
        {
            return numDocs;
        }

        private readonly CodecReader reader;
        private readonly IBits liveDocs;
        private readonly int numDocs;
        public AnonymousFilterCodecReader(CodecReader reader, IBits liveDocs, int numDocs) : base(reader)
        {
            this.reader = reader;
            this.liveDocs = liveDocs;
            this.numDocs = numDocs;
        }
    }
}
