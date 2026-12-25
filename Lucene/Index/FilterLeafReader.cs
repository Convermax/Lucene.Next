using System.Text;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A <c>FilterLeafReader</c> contains another LeafReader, which it uses as its basic source of
/// data, possibly transforming the data along the way or providing additional functionality. The
/// class <c>FilterLeafReader</c> itself simply implements all abstract methods of <c>IndexReader</c> with versions that pass all requests to the contained index reader. Subclasses
/// of <c>FilterLeafReader</c> may further override some of these methods and may also provide
/// additional methods and fields.
/// </para>
/// <para>
/// <b>NOTE</b>: If you override <c>GetLiveDocs()</c>, you will likely need to override <c>NumDocs()</c> as well and vice-versa.
/// </para>
/// <para>
/// <b>NOTE</b>: If this <see cref="FilterLeafReader"/> does not change the content the contained
/// reader, you could consider delegating calls to <c>GetCoreCacheHelper()</c> and <c>GetReaderCacheHelper()</c>.
/// </para>
/// </summary>
public abstract class FilterLeafReader : LeafReader
{
    /// <summary>
    /// Get the wrapped instance by <c>reader</c> as long as this reader is an instance of <see cref="Lucene.Index.FilterLeafReader"/>.
    /// </summary>
    public static LeafReader Unwrap(LeafReader reader)
    {
        while (reader is FilterLeafReader flr)
        {
            reader = flr.GetDelegate();
        }

        return reader;
    }

    /// <summary>
    /// Base class for filtering <see cref="Fields"/> implementations.
    /// </summary>
    public abstract class FilterFields : Fields
    {
        /// <summary>
        /// The underlying Fields instance.
        /// </summary>
        protected readonly Fields @in;
        /// <summary>
        /// Creates a new FilterFields.
        /// </summary>
        /// <param name = "in">the underlying Fields instance.</param>
        protected FilterFields(Fields @in)
        {
            if (@in == null)
            {
                throw new NullReferenceException("incoming Fields must not be null");
            }

            this.@in = @in;
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return @in.GetEnumerator();
        }

        public override Terms Terms(string field)
        {
            return @in.Terms(field);
        }

        public override int Size()
        {
            return @in.Count();
        }
    }

    /// <summary>
    /// <para>
    /// Base class for filtering <see cref="Lucene.Index.Terms"/> implementations.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: If the order of terms and documents is not changed, and if these terms are
    /// going to be intersected with automata, you could consider overriding <c>Intersect</c> for
    /// better performance.
    /// </para>
    /// </summary>
    public abstract class FilterTerms : Terms
    {
        /// <summary>
        /// The underlying Terms instance.
        /// </summary>
        protected readonly Terms @in;
        /// <summary>
        /// Creates a new FilterTerms
        /// </summary>
        /// <param name = "in">the underlying Terms instance.</param>
        protected FilterTerms(Terms @in)
        {
            if (@in == null)
            {
                throw new NullReferenceException("incoming Terms must not be null");
            }

            this.@in = @in;
        }

        public override TermsEnum GetEnumerator()
        {
            return @in.GetEnumerator();
        }

        public override long Size()
        {
            return @in.Size();
        }

        public override long GetSumTotalTermFreq()
        {
            return @in.GetSumTotalTermFreq();
        }

        public override long GetSumDocFreq()
        {
            return @in.GetSumDocFreq();
        }

        public override int GetDocCount()
        {
            return @in.GetDocCount();
        }

        public override bool HasFreqs()
        {
            return @in.HasFreqs();
        }

        public override bool HasOffsets()
        {
            return @in.HasOffsets();
        }

        public override bool HasPositions()
        {
            return @in.HasPositions();
        }

        public override bool HasPayloads()
        {
            return @in.HasPayloads();
        }

        public override object GetStats()
        {
            return @in.GetStats();
        }
    }

    /// <summary>
    /// Base class for filtering <see cref="TermsEnum"/> implementations.
    /// </summary>
    public abstract class FilterTermsEnum : TermsEnum
    {
        /// <summary>
        /// The underlying TermsEnum instance.
        /// </summary>
        protected readonly TermsEnum @in;
        /// <summary>
        /// Creates a new FilterTermsEnum
        /// </summary>
        /// <param name = "in">the underlying TermsEnum instance.</param>
        protected FilterTermsEnum(TermsEnum @in)
        {
            if (@in == null)
            {
                throw new NullReferenceException("incoming TermsEnum must not be null");
            }

            this.@in = @in;
        }

        public override AttributeSource Attributes()
        {
            return @in.Attributes();
        }

        public override TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            return @in.SeekCeil(text);
        }

        public override bool SeekExact(BytesRef text)
        {
            return @in.SeekExact(text);
        }

        public override void SeekExact(long ord)
        {
            @in.SeekExact(ord);
        }

        public override BytesRef Next()
        {
            return @in.Next();
        }

        public override BytesRef Term()
        {
            return @in.Term();
        }

        public override long Ord()
        {
            return @in.Ord();
        }

        public override int DocFreq()
        {
            return @in.DocFreq();
        }

        public override long TotalTermFreq()
        {
            return @in.TotalTermFreq();
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            return @in.Postings(reuse, flags);
        }

        public override ImpactsEnum Impacts(int flags)
        {
            return @in.Impacts(flags);
        }

        public override void SeekExact(BytesRef term, TermState state)
        {
            @in.SeekExact(term, state);
        }

        public override IOBooleanSupplier PrepareSeekExact(BytesRef text)
        {
            return @in.PrepareSeekExact(text);
        }

        public override TermState TermState()
        {
            return @in.TermState();
        }
    }

    /// <summary>
    /// Base class for filtering <see cref="PostingsEnum"/> implementations.
    /// </summary>
    public abstract class FilterPostingsEnum : PostingsEnum, IUnwrappable<PostingsEnum>
    {
        /// <summary>
        /// The underlying PostingsEnum instance.
        /// </summary>
        protected internal readonly PostingsEnum @in;
        /// <summary>
        /// Create a new FilterPostingsEnum
        /// </summary>
        /// <param name = "in">the underlying PostingsEnum instance.</param>
        protected FilterPostingsEnum(PostingsEnum @in)
        {
            if (@in == null)
            {
                throw new NullReferenceException("incoming PostingsEnum must not be null");
            }

            this.@in = @in;
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        public override int Freq()
        {
            return @in.Freq();
        }

        public override int NextDoc()
        {
            return @in.NextDoc();
        }

        public override int Advance(int target)
        {
            return @in.Advance(target);
        }

        public override int NextPosition()
        {
            return @in.NextPosition();
        }

        public override int StartOffset()
        {
            return @in.StartOffset();
        }

        public override int EndOffset()
        {
            return @in.EndOffset();
        }

        public override BytesRef GetPayload()
        {
            return @in.GetPayload();
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public virtual PostingsEnum Unwrap()
        {
            return @in;
        }
    }

    /// <summary>
    /// The underlying LeafReader.
    /// </summary>
    protected readonly LeafReader @in;
    /// <summary>
    /// <para>
    /// Construct a FilterLeafReader based on the specified base reader.
    /// </para>
    /// <para>
    /// Note that base reader is closed if this FilterLeafReader is closed.
    /// </para>
    /// </summary>
    /// <param name="in">specified base reader.</param>
    protected FilterLeafReader(LeafReader @in) : base()
    {
        if (@in == null)
        {
            throw new NullReferenceException("incoming LeafReader must not be null");
        }

        this.@in = @in;
    }

    public override IBits GetLiveDocs()
    {
        EnsureOpen();
        return @in.GetLiveDocs();
    }

    public override FieldInfos GetFieldInfos()
    {
        return @in.GetFieldInfos();
    }

    public override PointValues GetPointValues(string field)
    {
        return @in.GetPointValues(field);
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        return @in.GetFloatVectorValues(field);
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        return @in.GetFloat16VectorValues(field);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        return @in.GetByteVectorValues(field);
    }

    public override void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override TermVectors TermVectors()
    {
        EnsureOpen();
        return @in.TermVectors();
    }

    public override int NumDocs()
    {
        // Don't call ensureOpen() here (it could affect performance)
        return @in.NumDocs();
    }

    public override int MaxDoc()
    {
        // Don't call ensureOpen() here (it could affect performance)
        return @in.MaxDoc();
    }

    public override StoredFields StoredFields()
    {
        EnsureOpen();
        return @in.StoredFields();
    }

    protected internal override void DoClose()
    {
        @in.Dispose();
    }

    public override Terms Terms(string field)
    {
        EnsureOpen();
        return @in.Terms(field);
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder("FilterLeafReader(");
        buffer.Append(@in);
        buffer.Append(')');
        return buffer.ToString();
    }

    public override NumericDocValues GetNumericDocValues(string field)
    {
        EnsureOpen();
        return @in.GetNumericDocValues(field);
    }

    public override BinaryDocValues GetBinaryDocValues(string field)
    {
        EnsureOpen();
        return @in.GetBinaryDocValues(field);
    }

    public override SortedDocValues GetSortedDocValues(string field)
    {
        EnsureOpen();
        return @in.GetSortedDocValues(field);
    }

    public override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        EnsureOpen();
        return @in.GetSortedNumericDocValues(field);
    }

    public override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        EnsureOpen();
        return @in.GetSortedSetDocValues(field);
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        EnsureOpen();
        return @in.GetDocValuesSkipper(field);
    }

    public override NumericDocValues GetNormValues(string field)
    {
        EnsureOpen();
        return @in.GetNormValues(field);
    }

    public override LeafMetaData GetMetaData()
    {
        EnsureOpen();
        return @in.GetMetaData();
    }

    public override void CheckIntegrity()
    {
        EnsureOpen();
        @in.CheckIntegrity();
    }

    /// <summary>
    /// Returns the wrapped <see cref="Lucene.Index.LeafReader"/>.
    /// </summary>
    public virtual LeafReader GetDelegate()
    {
        return @in;
    }
}
