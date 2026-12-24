using Lucene.Codecs.Lucene90;
using Lucene.Codecs.Lucene94;
using Lucene.Codecs.Lucene99;
using Lucene.Codecs.PerField;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// <para>
/// Implements the Lucene 10.4 index format
/// </para>
/// <para>
/// If you want to reuse functionality of this codec in another codec, extend <see cref="Lucene.Codecs.FilterCodec"/>.
/// </para>
/// </summary>
/// <remarks>
/// <para>See <c>Lucene.Codecs.Lucene104</c> (package documentation for file format details.)</para>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// </remarks>
public class Lucene104Codec : Codec
{
    /// <summary>
    /// Configuration option for the codec.
    /// </summary>
    public enum Mode
    {
        // /**
        //  * Trade compression ratio for retrieval speed.
        //  */
        // BEST_SPEED(Lucene90StoredFieldsFormat.Mode.BEST_SPEED)
        /// <summary>
        /// Trade compression ratio for retrieval speed.
        /// </summary>
        BEST_SPEED,
        // /**
        //  * Trade retrieval speed for compression ratio.
        //  */
        // BEST_COMPRESSION(Lucene90StoredFieldsFormat.Mode.BEST_COMPRESSION)
        /// <summary>
        /// Trade retrieval speed for compression ratio.
        /// </summary>
        BEST_COMPRESSION
        // --------------------
        // TODO enum body members
        // private final Lucene90StoredFieldsFormat.Mode storedMode;
        // private Mode(Lucene90StoredFieldsFormat.Mode storedMode) {
        //     this.storedMode = Objects.requireNonNull(storedMode);
        // }
        // --------------------
    }

    private readonly TermVectorsFormat vectorsFormat = new Lucene90TermVectorsFormat();
    private readonly FieldInfosFormat fieldInfosFormat = new Lucene94FieldInfosFormat();
    private readonly SegmentInfoFormat segmentInfosFormat = new Lucene99SegmentInfoFormat();
    private readonly LiveDocsFormat liveDocsFormat = new Lucene90LiveDocsFormat();
    private readonly CompoundFormat compoundFormat = new Lucene90CompoundFormat();
    private readonly NormsFormat normsFormat = new Lucene90NormsFormat();
    private readonly PostingsFormat defaultPostingsFormat;
    private readonly PostingsFormat postingsFormat;
    private sealed class AnonymousPerFieldPostingsFormat : PerFieldPostingsFormat
    {
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            return this.pclass.GetPostingsFormatForField(field);
        }

        private readonly Lucene104Codec pclass;
        public AnonymousPerFieldPostingsFormat(Lucene104Codec pclass)
        {
            this.pclass = pclass;
        }
    }

    private readonly DocValuesFormat defaultDVFormat;
    private readonly DocValuesFormat docValuesFormat;
    private sealed class AnonymousPerFieldDocValuesFormat : PerFieldDocValuesFormat
    {
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return this.pclass.GetDocValuesFormatForField(field);
        }

        private readonly Lucene104Codec pclass;
        public AnonymousPerFieldDocValuesFormat(Lucene104Codec pclass)
        {
            this.pclass = pclass;
        }
    }

    private readonly KnnVectorsFormat defaultKnnVectorsFormat;
    private readonly KnnVectorsFormat knnVectorsFormat;
    private sealed class AnonymousPerFieldKnnVectorsFormat : PerFieldKnnVectorsFormat
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return this.pclass.GetKnnVectorsFormatForField(field);
        }

        private readonly Lucene104Codec pclass;
        public AnonymousPerFieldKnnVectorsFormat(Lucene104Codec pclass)
        {
            this.pclass = pclass;
        }
    }

    private readonly StoredFieldsFormat storedFieldsFormat;
    /// <summary>
    /// Instantiates a new codec.
    /// </summary>
    public Lucene104Codec() : this(Mode.BEST_SPEED)
    {
    }

    /// <summary>
    /// Instantiates a new codec, specifying the stored fields compression mode to use.
    /// </summary>
    /// <param name = "mode">stored fields compression mode to use for newly flushed/merged segments.</param>
    public Lucene104Codec(Mode mode) : base("Lucene104")
    {
        this.storedFieldsFormat = new Lucene90StoredFieldsFormat(Objects.RequireNonNull(mode).StoredMode());
        this.defaultPostingsFormat = new Lucene104PostingsFormat();
        this.defaultDVFormat = new Lucene90DocValuesFormat();
        this.defaultKnnVectorsFormat = new Lucene99HnswVectorsFormat();
        this.postingsFormat = new AnonymousPerFieldPostingsFormat(this);
        this.docValuesFormat = new AnonymousPerFieldDocValuesFormat(this);
        this.knnVectorsFormat = new AnonymousPerFieldKnnVectorsFormat(this);
    }

    public override StoredFieldsFormat StoredFieldsFormat()
    {
        return storedFieldsFormat;
    }

    public override TermVectorsFormat TermVectorsFormat()
    {
        return vectorsFormat;
    }

    public override PostingsFormat PostingsFormat()
    {
        return postingsFormat;
    }

    public override FieldInfosFormat FieldInfosFormat()
    {
        return fieldInfosFormat;
    }

    public override SegmentInfoFormat SegmentInfoFormat()
    {
        return segmentInfosFormat;
    }

    public override LiveDocsFormat LiveDocsFormat()
    {
        return liveDocsFormat;
    }

    public override CompoundFormat CompoundFormat()
    {
        return compoundFormat;
    }

    public override PointsFormat PointsFormat()
    {
        return new Lucene90PointsFormat();
    }

    public override KnnVectorsFormat KnnVectorsFormat()
    {
        return knnVectorsFormat;
    }

    /// <summary>
    /// <para>
    /// Returns the postings format that should be used for writing new segments of <c>field</c>.
    /// </para>
    /// <para>
    /// The default implementation always returns "Lucene104".
    /// </para>
    /// <para>
    /// <b>WARNING:</b> if you subclass, you are responsible for index backwards compatibility:
    /// future version of Lucene are only guaranteed to be able to read the default implementation,
    /// </para>
    /// </summary>
    public virtual PostingsFormat GetPostingsFormatForField(string field)
    {
        return defaultPostingsFormat;
    }

    /// <summary>
    /// <para>
    /// Returns the docvalues format that should be used for writing new segments of <c>field</c>
    /// .
    /// </para>
    /// <para>
    /// The default implementation always returns "Lucene90".
    /// </para>
    /// <para>
    /// <b>WARNING:</b> if you subclass, you are responsible for index backwards compatibility:
    /// future version of Lucene are only guaranteed to be able to read the default implementation.
    /// </para>
    /// </summary>
    public virtual DocValuesFormat GetDocValuesFormatForField(string field)
    {
        return defaultDVFormat;
    }

    /// <summary>
    /// <para>
    /// Returns the vectors format that should be used for writing new segments of <c>field</c>
    /// </para>
    /// <para>
    /// The default implementation always returns "Lucene99HnswVectorsFormat".
    /// </para>
    /// <para>
    /// <b>WARNING:</b> if you subclass, you are responsible for index backwards compatibility:
    /// future version of Lucene are only guaranteed to be able to read the default implementation.
    /// </para>
    /// </summary>
    public virtual KnnVectorsFormat GetKnnVectorsFormatForField(string field)
    {
        return defaultKnnVectorsFormat;
    }

    public override DocValuesFormat DocValuesFormat()
    {
        return docValuesFormat;
    }

    public override NormsFormat NormsFormat()
    {
        return normsFormat;
    }
}

public static class Lucene100CodecModeUtils
{
    static Dictionary<Lucene104Codec.Mode, Lucene90StoredFieldsFormat.Mode> IndexMap = new Dictionary<Lucene104Codec.Mode, Lucene90StoredFieldsFormat.Mode>
    {
        { Lucene104Codec.Mode.BEST_SPEED, Lucene90StoredFieldsFormat.Mode.BEST_SPEED },
        { Lucene104Codec.Mode.BEST_COMPRESSION, Lucene90StoredFieldsFormat.Mode.BEST_COMPRESSION }
    };

    public static Lucene90StoredFieldsFormat.Mode StoredMode(this Lucene104Codec.Mode val)
    {
        return IndexMap[val];
    }
}
