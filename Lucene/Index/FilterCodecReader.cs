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
/// reader, you could consider delegating calls to <c>CoreCacheHelper</c> and <c>ReaderCacheHelper</c>.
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
            reader = fcr.Delegate;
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

    public override StoredFieldsReader FieldsReader => @in.FieldsReader;

    public override TermVectorsReader TermVectorsReader => @in.TermVectorsReader;

    public override NormsProducer NormsReader => @in.NormsReader;

    public override DocValuesProducer DocValuesReader => @in.DocValuesReader;

    public override FieldsProducer PostingsReader => @in.PostingsReader;

    public override IBits LiveDocs => @in.LiveDocs;

    public override FieldInfos FieldInfos => @in.FieldInfos;

    public override PointsReader PointsReader => @in.PointsReader;

    public override KnnVectorsReader VectorReader => @in.VectorReader;

    public override int NumDocs => @in.NumDocs;

    public override int MaxDoc => @in.MaxDoc;

    public override LeafMetaData MetaData => @in.MetaData;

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
    public virtual CodecReader Delegate => @in;

    /// <summary>
    /// Returns a filtered codec reader with the given live docs and numDocs.
    /// </summary>
    internal static FilterCodecReader WrapLiveDocs(CodecReader reader, IBits liveDocs, int numDocs)
    {
        return new AnonymousFilterCodecReader(reader, liveDocs, numDocs);
    }

    private sealed class AnonymousFilterCodecReader : FilterCodecReader
    {
        public override ICacheHelper CoreCacheHelper => reader.CoreCacheHelper;

        public override ICacheHelper ReaderCacheHelper
        {
            get
            {
                // we are altering live docs
                return null;
            }
        }

        public override IBits LiveDocs => liveDocs;

        public override int NumDocs => numDocs;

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
