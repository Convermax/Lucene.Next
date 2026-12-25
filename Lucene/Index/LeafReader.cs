using Lucene.Search;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// <c>LeafReader</c> is an abstract class, providing an interface for accessing an index. Search of
/// an index is done entirely through this abstract interface, so that any subclass which implements
/// it is searchable. IndexReaders implemented by this subclass do not consist of several
/// sub-readers, they are atomic. They support retrieval of stored fields, doc values, terms, and
/// postings.
/// </para>
/// <para>
/// For efficiency, in this API documents are often referred to via <i>document numbers</i>,
/// non-negative integers which each name a unique document in the index. These document numbers are
/// ephemeral -- they may change as documents are added to and deleted from an index. Clients should
/// thus not rely on a given document having the same number between sessions.
/// </para>
/// <para>
/// <b>NOTE</b>: <see cref="IndexReader"/> instances are completely thread safe, meaning multiple
/// threads can call any of its methods, concurrently. If your application requires external
/// synchronization, you should <b>not</b> synchronize on the <c>IndexReader</c> instance; use
/// your own (non-Lucene) objects instead.
/// </para>
/// </summary>
public abstract class LeafReader : IndexReader
{
    private readonly LeafReaderContext readerContext;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected LeafReader() : base()
    {
        readerContext = new LeafReaderContext(this);
    }

    public override LeafReaderContext GetContext()
    {
        EnsureOpen();
        return readerContext;
    }

    /// <summary>
    /// <para>
    /// Optional method: Return a <see cref="Lucene.Index.IndexReader.ICacheHelper"/> that can be used to cache based on
    /// the content of this leaf regardless of deletions. Two readers that have the same data but
    /// different sets of deleted documents or doc values updates may be considered equal. Consider
    /// using <c>GetReaderCacheHelper</c> if you need deletions or dv updates to be taken into
    /// account.
    /// </para>
    /// <para>
    /// A return value of <c>null</c> indicates that this reader is not suited for caching, which
    /// is typically the case for short-lived wrappers that alter the content of the wrapped leaf
    /// reader.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract ICacheHelper GetCoreCacheHelper();
    public override int DocFreq(Term term)
    {
        Terms terms = Index.Terms.GetTerms(this, term.Field());
        TermsEnum termsEnum = terms.GetEnumerator();
        if (termsEnum.SeekExact(term.Bytes()))
        {
            return termsEnum.DocFreq();
        }
        else
        {
            return 0;
        }
    }

    /// <summary>
    /// Returns the number of documents containing the term <c>t</c>. This method returns 0 if
    /// the term or field does not exists. This method does not take into account deleted documents
    /// that have not yet been merged away.
    /// </summary>
    public override long TotalTermFreq(Term term)
    {
        Terms terms = Index.Terms.GetTerms(this, term.Field());
        TermsEnum termsEnum = terms.GetEnumerator();
        if (termsEnum.SeekExact(term.Bytes()))
        {
            return termsEnum.TotalTermFreq();
        }
        else
        {
            return 0;
        }
    }

    public override long GetSumDocFreq(string field)
    {
        Terms terms = Terms(field);
        if (terms == null)
        {
            return 0;
        }

        return terms.GetSumDocFreq();
    }

    public override int GetDocCount(string field)
    {
        Terms terms = Terms(field);
        if (terms == null)
        {
            return 0;
        }

        return terms.GetDocCount();
    }

    public override long GetSumTotalTermFreq(string field)
    {
        Terms terms = Terms(field);
        if (terms == null)
        {
            return 0;
        }

        return terms.GetSumTotalTermFreq();
    }

    /// <summary>
    /// Returns the <see cref="Lucene.Index.Terms"/> index for this field, or null if it has none.
    /// </summary>
    public abstract Terms Terms(string field);
    /// <summary>
    /// <para>
    /// Returns <see cref="PostingsEnum"/> for the specified term. This will return null if either the field
    /// or term does not exist.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> The returned <see cref="PostingsEnum"/> may contain deleted docs.
    /// </para>
    /// </summary>
    /// <seealso cref="TermsEnum.Postings(PostingsEnum)"/>
    public PostingsEnum Postings(Term term, int flags)
    {
        if (Asserts.Enabled && !(term.Field() != null))
            throw new InvalidOperationException("term.Field()!=null");
        if (Asserts.Enabled && !(term.Bytes() != null))
            throw new InvalidOperationException("term.Bytes()!=null");
        Terms terms = Index.Terms.GetTerms(this, term.Field());
        TermsEnum termsEnum = terms.GetEnumerator();
        if (termsEnum.SeekExact(term.Bytes()))
        {
            return termsEnum.Postings(null, flags);
        }

        return null;
    }

    /// <summary>
    /// <para>
    /// Returns <see cref="PostingsEnum"/> for the specified term with <see cref="PostingsEnum.FREQS"/>.
    /// </para>
    /// <para>
    /// Use this method if you only require documents and frequencies, and do not need any proximity
    /// data. This method is equivalent to <see cref="Postings(Term, int)">postings(term, PostingsEnum.FREQS)</see>
    /// </para>
    /// <para>
    /// <b>NOTE:</b> The returned <see cref="PostingsEnum"/> may contain deleted docs.
    /// </para>
    /// </summary>
    /// <seealso cref="Postings(Term, int)"/>
    public PostingsEnum Postings(Term term)
    {
        return Postings(term, PostingsEnum.FREQS);
    }

    /// <summary>
    /// Returns <see cref="NumericDocValues"/> for this field, or null if no numeric doc values were indexed
    /// for this field. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract NumericDocValues GetNumericDocValues(string field);
    /// <summary>
    /// Returns <see cref="BinaryDocValues"/> for this field, or null if no binary doc values were indexed
    /// for this field. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract BinaryDocValues GetBinaryDocValues(string field);
    /// <summary>
    /// Returns <see cref="SortedDocValues"/> for this field, or null if no <see cref="SortedDocValues"/> were
    /// indexed for this field. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract SortedDocValues GetSortedDocValues(string field);
    /// <summary>
    /// Returns <see cref="SortedNumericDocValues"/> for this field, or null if no <see cref="SortedNumericDocValues"/> were indexed for this field. The returned instance should only be used
    /// by a single thread.
    /// </summary>
    public abstract SortedNumericDocValues GetSortedNumericDocValues(string field);
    /// <summary>
    /// Returns <see cref="SortedSetDocValues"/> for this field, or null if no <see cref="SortedSetDocValues"/>
    /// were indexed for this field. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract SortedSetDocValues GetSortedSetDocValues(string field);
    /// <summary>
    /// Returns <see cref="NumericDocValues"/> representing norms for this field, or null if no <see cref="NumericDocValues"/> were indexed. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract NumericDocValues GetNormValues(string field);
    /// <summary>
    /// Returns a <see cref="DocValuesSkipper"/> allowing skipping ranges of doc IDs that are not of
    /// interest, or <c>null</c> if a skip index was not indexed. The returned instance should be
    /// confined to the thread that created it.
    /// </summary>
    public abstract DocValuesSkipper GetDocValuesSkipper(string field);
    /// <summary>
    /// Returns <see cref="FloatVectorValues"/> for this field, or null if no <see cref="FloatVectorValues"/> were
    /// indexed. The returned instance should only be used by a single thread.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract FloatVectorValues GetFloatVectorValues(string field);

    /// <summary>
    /// <para>
    /// Returns <see cref="FloatVectorValues"/> for this field, to be read with the given access pattern,
    /// such as <c>DataAccessHint.SEQUENTIAL</c> to read all vectors in order, or null if no <see cref="FloatVectorValues"/> were indexed. The returned instance should only be used by a single thread.
    /// </para>
    /// <para>
    /// The default implementation ignores <c>access</c>.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        return GetFloatVectorValues(field);
    }

    /// <summary>
    /// Returns <see cref="Float16VectorValues"/> for this field, or null if no <see cref="Float16VectorValues"/>
    /// were indexed. The returned instance should only be used by a single thread.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract Float16VectorValues GetFloat16VectorValues(string field);

    /// <summary>
    /// Returns <see cref="ByteVectorValues"/> for this field, or null if no <see cref="ByteVectorValues"/> were
    /// indexed. The returned instance should only be used by a single thread.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract ByteVectorValues GetByteVectorValues(string field);
    /// <summary>
    /// <para>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// </para>
    /// <para>
    /// The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// </para>
    /// <para>
    /// The returned <see cref="TopDocs"/> will contain a <see cref="ScoreDoc"/> for each nearest neighbor,
    /// sorted in order of their similarity to the query vector (decreasing scores). The <see cref="TotalHits"/> contains the number of documents visited during the search. If the search stopped
    /// early because it hit <c>visitedLimit</c>, it is indicated through the relation <c>TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO</c>.
    /// </para>
    /// </summary>
    /// <param name="field">the vector field to search</param>
    /// <param name="target">the vector-valued query</param>
    /// <param name="k">the number of docs to return</param>
    /// <param name="acceptDocs"><see cref="AcceptDocs"/> that represents the allowed documents to match</param>
    /// <param name="visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <returns>the k nearest neighbor documents, along with their (searchStrategy-specific) scores.</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public TopDocs SearchNearestVectors(string field, float[] target, int k, AcceptDocs acceptDocs, int visitedLimit)
    {
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0)
        {
            return TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
        }

        FloatVectorValues floatVectorValues = GetFloatVectorValues(fi.name);
        if (floatVectorValues == null)
        {
            return TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
        }

        k = Math.Min(k, floatVectorValues.Size());
        if (k == 0)
        {
            return TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
        }

        IKnnCollector collector = new TopKnnCollector(k, visitedLimit);
        SearchNearestVectors(field, target, collector, acceptDocs);
        return collector.TopDocs();
    }

    /// <summary>
    /// <para>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// </para>
    /// <para>
    /// The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// </para>
    /// <para>
    /// The returned <see cref="TopDocs"/> will contain a <see cref="ScoreDoc"/> for each nearest neighbor,
    /// sorted in order of their similarity to the query vector (decreasing scores). The <see cref="TotalHits"/> contains the number of documents visited during the search. If the search stopped
    /// early because it hit <c>visitedLimit</c>, it is indicated through the relation <c>TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO</c>.
    /// </para>
    /// </summary>
    /// <param name="field">the vector field to search</param>
    /// <param name="target">the vector-valued query</param>
    /// <param name="k">the number of docs to return</param>
    /// <param name="acceptDocs"><see cref="AcceptDocs"/> that represents the allowed documents to match</param>
    /// <param name="visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <returns>the k nearest neighbor documents, along with their (searchStrategy-specific) scores.</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public TopDocs SearchNearestVectors(string field, byte[] target, int k, AcceptDocs acceptDocs, int visitedLimit)
    {
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0)
        {
            return TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
        }

        ByteVectorValues byteVectorValues = GetByteVectorValues(fi.name);
        if (byteVectorValues == null)
        {
            return TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
        }

        k = Math.Min(k, byteVectorValues.Size());
        if (k == 0)
        {
            return TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
        }

        IKnnCollector collector = new TopKnnCollector(k, visitedLimit);
        SearchNearestVectors(field, target, collector, acceptDocs);
        return collector.TopDocs();
    }

    /// <summary>
    /// <para>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// </para>
    /// <para>
    /// The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// </para>
    /// <para>
    /// The returned <see cref="TopDocs"/> will contain a <see cref="ScoreDoc"/> for each nearest neighbor,
    /// sorted in order of their similarity to the query vector (decreasing scores). The <see cref="TotalHits"/> contains the number of documents visited during the search. If the search stopped
    /// early because it hit <c>visitedLimit</c>, it is indicated through the relation <c>TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO</c>.
    /// </para>
    /// </summary>
    /// <param name="field">the vector field to search</param>
    /// <param name="target">the fp16 vector-valued query</param>
    /// <param name="k">the number of docs to return</param>
    /// <param name="acceptDocs"><see cref="AcceptDocs"/> that represents the allowed documents to match</param>
    /// <param name="visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <returns>the k nearest neighbor documents, along with their (searchStrategy-specific) scores.</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public TopDocs SearchNearestVectors(string field, short[] target, int k, AcceptDocs acceptDocs, int visitedLimit)
    {
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0)
        {
            return TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
        }

        Float16VectorValues vectorValues = GetFloat16VectorValues(fi.name);
        if (vectorValues == null)
        {
            return TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
        }

        k = Math.Min(k, vectorValues.Size());
        if (k == 0)
        {
            return TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
        }

        IKnnCollector collector = new TopKnnCollector(k, visitedLimit);
        SearchNearestVectors(field, target, collector, acceptDocs);
        return collector.TopDocs();
    }

    /// <summary>
    /// <para>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// </para>
    /// <para>
    /// The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// </para>
    /// <para>
    /// The returned <see cref="TopDocs"/> will contain a <see cref="ScoreDoc"/> for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The <see cref="TotalHits"/>
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit <c>visitedLimit</c>, it is indicated through the relation <c>TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO</c>.
    /// </para>
    /// <para>
    /// The behavior is undefined if the given field doesn't have KNN vectors enabled on its <see cref="FieldInfo"/>. The return value is never <c>null</c>.
    /// </para>
    /// </summary>
    /// <param name="field">the vector field to search</param>
    /// <param name="target">the vector-valued query</param>
    /// <param name="knnCollector">collector with settings for gathering the vector results.</param>
    /// <param name="acceptDocs"><see cref="AcceptDocs"/> that represents the allowed documents to match</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs);

    /// <summary>
    /// <para>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// </para>
    /// <para>
    /// The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// </para>
    /// <para>
    /// The returned <see cref="TopDocs"/> will contain a <see cref="ScoreDoc"/> for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The <see cref="TotalHits"/>
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit <c>visitedLimit</c>, it is indicated through the relation <c>TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO</c>.
    /// </para>
    /// <para>
    /// The behavior is undefined if the given field doesn't have KNN vectors enabled on its <see cref="FieldInfo"/>. The return value is never <c>null</c>.
    /// </para>
    /// </summary>
    /// <param name="field">the vector field to search</param>
    /// <param name="target">the fp16 vector-valued query</param>
    /// <param name="knnCollector">collector with settings for gathering the vector results.</param>
    /// <param name="acceptDocs"><see cref="AcceptDocs"/> that represents the allowed documents to match</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs);

    /// <summary>
    /// <para>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// </para>
    /// <para>
    /// The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// </para>
    /// <para>
    /// The returned <see cref="TopDocs"/> will contain a <see cref="ScoreDoc"/> for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The <see cref="TotalHits"/>
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit <c>visitedLimit</c>, it is indicated through the relation <c>TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO</c>.
    /// </para>
    /// <para>
    /// The behavior is undefined if the given field doesn't have KNN vectors enabled on its <see cref="FieldInfo"/>. The return value is never <c>null</c>.
    /// </para>
    /// </summary>
    /// <param name="field">the vector field to search</param>
    /// <param name="target">the vector-valued query</param>
    /// <param name="knnCollector">collector with settings for gathering the vector results.</param>
    /// <param name="acceptDocs"><see cref="AcceptDocs"/> that represents the allowed documents to match</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs);
    /// <summary>
    /// <para>
    /// Get the <see cref="FieldInfos"/> describing all fields in this reader.
    /// </para>
    /// <para>
    /// Note: Implementations should cache the FieldInfos instance returned by this method such that
    /// subsequent calls to this method return the same instance.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract FieldInfos GetFieldInfos();
    /// <summary>
    /// <para>
    /// Returns the <see cref="IBits"/> representing live (not deleted) docs. A set bit indicates the doc ID
    /// has not been deleted. If this method returns null it means there are no deleted documents (all
    /// documents are live).
    /// </para>
    /// <para>
    /// The returned instance has been safely published for use by multiple threads without
    /// additional synchronization.
    /// </para>
    /// </summary>
    public abstract IBits GetLiveDocs();
    /// <summary>
    /// <para>
    /// Returns a <see cref="ILiveDocs"/> view with efficient iteration support, or null if not available.
    /// When non-null, provides O(deletedDocs) iteration via <c>LiveDocs.DeletedDocsIterator()</c>
    /// instead of O(maxDoc) scanning. Callers should fall back to <see cref="GetLiveDocs()"/> when null.
    /// </para>
    /// <para>
    /// This method enables consumers to opt into efficient deleted document iteration when the
    /// underlying implementation supports it (e.g., SparseLiveDocs or DenseLiveDocs).
    /// </para>
    /// <para>
    /// Default implementation returns the <see cref="ILiveDocs"/> instance if <see cref="GetLiveDocs()"/>
    /// implements that interface.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual ILiveDocs GetLiveDocsWithDeletedIterator()
    {
        IBits bits = GetLiveDocs();
        return bits is ILiveDocs ? (ILiveDocs)bits : null;
    }

    /// <summary>
    /// Returns the <see cref="PointValues"/> used for numeric or spatial searches for the given field, or
    /// null if there are no point fields.
    /// </summary>
    public abstract PointValues GetPointValues(string field);
    /// <summary>
    /// <para>
    /// Checks consistency of this reader.
    /// </para>
    /// <para>
    /// Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract void CheckIntegrity();
    /// <summary>
    /// Return metadata about this leaf.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract LeafMetaData GetMetaData();
}
