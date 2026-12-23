using Lucene.Search;
using Lucene.Util;
using Lucene.Store;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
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
    /// Optional method: Return a {@link IndexReader.CacheHelper} that can be used to cache based on
    /// the content of this leaf regardless of deletions. Two readers that have the same data but
    /// different sets of deleted documents or doc values updates may be considered equal. Consider
    /// using {@link #getReaderCacheHelper} if you need deletions or dv updates to be taken into
    /// account.
    /// 
    /// <p>A return value of {@code null} indicates that this reader is not suited for caching, which
    /// is typically the case for short-lived wrappers that alter the content of the wrapped leaf
    /// reader.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract CacheHelper GetCoreCacheHelper();
    public override int DocFreq(Term term)
    {
        Terms terms = Index.Terms.GetTerms(this, term.Field());
        Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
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
    /// Returns the number of documents containing the term <code>t</code>. This method returns 0 if
    /// the term or field does not exists. This method does not take into account deleted documents
    /// that have not yet been merged away.
    /// </summary>
    public override long TotalTermFreq(Term term)
    {
        Terms terms = Index.Terms.GetTerms(this, term.Field());
        Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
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
    /// Returns the {@link Terms} index for this field, or null if it has none.
    /// </summary>
    public abstract Terms Terms(string field);
    /// <summary>
    /// Returns {@link PostingsEnum} for the specified term. This will return null if either the field
    /// or term does not exist.
    /// 
    /// <p><b>NOTE:</b> The returned {@link PostingsEnum} may contain deleted docs.
    /// </summary>
    /// <remarks>@seeTermsEnum#postings(PostingsEnum)</remarks>
    public PostingsEnum Postings(Term term, int flags)
    {
        if (Asserts.Enabled && !(term.Field() != null))
            throw new InvalidOperationException("term.Field()!=null");
        if (Asserts.Enabled && !(term.Bytes() != null))
            throw new InvalidOperationException("term.Bytes()!=null");
        Terms terms = Index.Terms.GetTerms(this, term.Field());
        Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        if (termsEnum.SeekExact(term.Bytes()))
        {
            return termsEnum.Postings(null, flags);
        }

        return null;
    }

    /// <summary>
    /// Returns {@link PostingsEnum} for the specified term with {@link PostingsEnum#FREQS}.
    /// 
    /// <p>Use this method if you only require documents and frequencies, and do not need any proximity
    /// data. This method is equivalent to {@link #postings(Term, int) postings(term,
    /// PostingsEnum.FREQS)}
    /// 
    /// <p><b>NOTE:</b> The returned {@link PostingsEnum} may contain deleted docs.
    /// </summary>
    /// <remarks>@see#postings(Term, int)</remarks>
    public PostingsEnum Postings(Term term)
    {
        return Postings(term, PostingsEnum.FREQS);
    }

    /// <summary>
    /// Returns {@link NumericDocValues} for this field, or null if no numeric doc values were indexed
    /// for this field. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract NumericDocValues GetNumericDocValues(string field);
    /// <summary>
    /// Returns {@link BinaryDocValues} for this field, or null if no binary doc values were indexed
    /// for this field. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract BinaryDocValues GetBinaryDocValues(string field);
    /// <summary>
    /// Returns {@link SortedDocValues} for this field, or null if no {@link SortedDocValues} were
    /// indexed for this field. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract SortedDocValues GetSortedDocValues(string field);
    /// <summary>
    /// Returns {@link SortedNumericDocValues} for this field, or null if no {@link
    /// SortedNumericDocValues} were indexed for this field. The returned instance should only be used
    /// by a single thread.
    /// </summary>
    public abstract SortedNumericDocValues GetSortedNumericDocValues(string field);
    /// <summary>
    /// Returns {@link SortedSetDocValues} for this field, or null if no {@link SortedSetDocValues}
    /// were indexed for this field. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract SortedSetDocValues GetSortedSetDocValues(string field);
    /// <summary>
    /// Returns {@link NumericDocValues} representing norms for this field, or null if no {@link
    /// NumericDocValues} were indexed. The returned instance should only be used by a single thread.
    /// </summary>
    public abstract NumericDocValues GetNormValues(string field);
    /// <summary>
    /// Returns a {@link DocValuesSkipper} allowing skipping ranges of doc IDs that are not of
    /// interest, or {@code null} if a skip index was not indexed. The returned instance should be
    /// confined to the thread that created it.
    /// </summary>
    public abstract DocValuesSkipper GetDocValuesSkipper(string field);
    /// <summary>
    /// Returns {@link FloatVectorValues} for this field, or null if no {@link FloatVectorValues} were
    /// indexed. The returned instance should only be used by a single thread.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract FloatVectorValues GetFloatVectorValues(string field);

    /// <summary>
    /// Returns {@link FloatVectorValues} for this field, to be read with the given access pattern,
    /// such as {@link DataAccessHint#SEQUENTIAL} to read all vectors in order, or null if no {@link
    /// FloatVectorValues} were indexed. The returned instance should only be used by a single thread.
    ///
    /// <p>The default implementation ignores {@code access}.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        return GetFloatVectorValues(field);
    }

    /// <summary>
    /// Returns {@link Float16VectorValues} for this field, or null if no {@link Float16VectorValues}
    /// were indexed. The returned instance should only be used by a single thread.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract Float16VectorValues GetFloat16VectorValues(string field);

    /// <summary>
    /// Returns {@link ByteVectorValues} for this field, or null if no {@link ByteVectorValues} were
    /// indexed. The returned instance should only be used by a single thread.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract ByteVectorValues GetByteVectorValues(string field);
    /// <summary>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// 
    /// <p>The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// 
    /// <p>The returned {@link TopDocs} will contain a {@link ScoreDoc} for each nearest neighbor,
    /// sorted in order of their similarity to the query vector (decreasing scores). The {@link
    /// TotalHits} contains the number of documents visited during the search. If the search stopped
    /// early because it hit {@code visitedLimit}, it is indicated through the relation {@code
    /// TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the vector-valued query</param>
    /// <param name = "k">the number of docs to return</param>
    /// <param name = "acceptDocs">{@link AcceptDocs} that represents the allowed documents to match</param>
    /// <param name = "visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <returns>the k nearest neighbor documents, along with their (searchStrategy-specific) scores.</returns>
    /// <remarks>@lucene.experimental</remarks>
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

        KnnCollector collector = new TopKnnCollector(k, visitedLimit);
        SearchNearestVectors(field, target, collector, acceptDocs);
        return collector.TopDocs();
    }

    /// <summary>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// 
    /// <p>The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// 
    /// <p>The returned {@link TopDocs} will contain a {@link ScoreDoc} for each nearest neighbor,
    /// sorted in order of their similarity to the query vector (decreasing scores). The {@link
    /// TotalHits} contains the number of documents visited during the search. If the search stopped
    /// early because it hit {@code visitedLimit}, it is indicated through the relation {@code
    /// TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the vector-valued query</param>
    /// <param name = "k">the number of docs to return</param>
    /// <param name = "acceptDocs">{@link AcceptDocs} that represents the allowed documents to match</param>
    /// <param name = "visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <returns>the k nearest neighbor documents, along with their (searchStrategy-specific) scores.</returns>
    /// <remarks>@lucene.experimental</remarks>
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

        KnnCollector collector = new TopKnnCollector(k, visitedLimit);
        SearchNearestVectors(field, target, collector, acceptDocs);
        return collector.TopDocs();
    }

    /// <summary>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// 
    /// <p>The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// 
    /// <p>The returned {@link TopDocs} will contain a {@link ScoreDoc} for each nearest neighbor,
    /// sorted in order of their similarity to the query vector (decreasing scores). The {@link
    /// TotalHits} contains the number of documents visited during the search. If the search stopped
    /// early because it hit {@code visitedLimit}, it is indicated through the relation {@code
    /// TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the fp16 vector-valued query</param>
    /// <param name = "k">the number of docs to return</param>
    /// <param name = "acceptDocs">{@link AcceptDocs} that represents the allowed documents to match</param>
    /// <param name = "visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <returns>the k nearest neighbor documents, along with their (searchStrategy-specific) scores.</returns>
    /// <remarks>@lucene.experimental</remarks>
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

        KnnCollector collector = new TopKnnCollector(k, visitedLimit);
        SearchNearestVectors(field, target, collector, acceptDocs);
        return collector.TopDocs();
    }

    /// <summary>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    ///
    /// <p>The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    ///
    /// <p>The returned {@link TopDocs} will contain a {@link ScoreDoc} for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The {@link TotalHits}
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit {@code visitedLimit}, it is indicated through the relation {@code
    /// TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO}.
    /// 
    /// <p>The behavior is undefined if the given field doesn't have KNN vectors enabled on its {@link
    /// FieldInfo}. The return value is never {@code null}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the vector-valued query</param>
    /// <param name = "knnCollector">collector with settings for gathering the vector results.</param>
    /// <param name = "acceptDocs">{@link AcceptDocs} that represents the allowed documents to match</param>
    /// <remarks>@lucene.experimental</remarks>
    public abstract void SearchNearestVectors(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs);

    /// <summary>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    ///
    /// <p>The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    ///
    /// <p>The returned {@link TopDocs} will contain a {@link ScoreDoc} for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The {@link TotalHits}
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit {@code visitedLimit}, it is indicated through the relation {@code
    /// TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO}.
    ///
    /// <p>The behavior is undefined if the given field doesn't have KNN vectors enabled on its {@link
    /// FieldInfo}. The return value is never {@code null}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the fp16 vector-valued query</param>
    /// <param name = "knnCollector">collector with settings for gathering the vector results.</param>
    /// <param name = "acceptDocs">{@link AcceptDocs} that represents the allowed documents to match</param>
    /// <remarks>@lucene.experimental</remarks>
    public abstract void SearchNearestVectors(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs);

    /// <summary>
    /// Return the k nearest neighbor documents as determined by comparison of their vector values for
    /// this field, to the given vector, by the field's similarity function. The score of each document
    /// is derived from the vector similarity in a way that ensures scores are positive and that a
    /// larger score corresponds to a higher ranking.
    /// 
    /// <p>The search is allowed to be approximate, meaning the results are not guaranteed to be the
    /// true k closest neighbors. For large values of k (for example when k is close to the total
    /// number of documents), the search may also retrieve fewer than k documents.
    /// 
    /// <p>The returned {@link TopDocs} will contain a {@link ScoreDoc} for each nearest neighbor, in
    /// order of their similarity to the query vector (decreasing scores). The {@link TotalHits}
    /// contains the number of documents visited during the search. If the search stopped early because
    /// it hit {@code visitedLimit}, it is indicated through the relation {@code
    /// TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO}.
    /// 
    /// <p>The behavior is undefined if the given field doesn't have KNN vectors enabled on its {@link
    /// FieldInfo}. The return value is never {@code null}.
    /// </summary>
    /// <param name = "field">the vector field to search</param>
    /// <param name = "target">the vector-valued query</param>
    /// <param name = "knnCollector">collector with settings for gathering the vector results.</param>
    /// <param name = "acceptDocs">{@link AcceptDocs} that represents the allowed documents to match</param>
    /// <remarks>@lucene.experimental</remarks>
    public abstract void SearchNearestVectors(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs);
    /// <summary>
    /// Get the {@link FieldInfos} describing all fields in this reader.
    /// 
    /// <p>Note: Implementations should cache the FieldInfos instance returned by this method such that
    /// subsequent calls to this method return the same instance.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract FieldInfos GetFieldInfos();
    /// <summary>
    /// Returns the {@link Bits} representing live (not deleted) docs. A set bit indicates the doc ID
    /// has not been deleted. If this method returns null it means there are no deleted documents (all
    /// documents are live).
    /// 
    /// <p>The returned instance has been safely published for use by multiple threads without
    /// additional synchronization.
    /// </summary>
    public abstract Bits GetLiveDocs();
    /// <summary>
    /// Returns a {@link LiveDocs} view with efficient iteration support, or null if not available.
    /// When non-null, provides O(deletedDocs) iteration via {@link LiveDocs#deletedDocsIterator()}
    /// instead of O(maxDoc) scanning. Callers should fall back to {@link #getLiveDocs()} when null.
    /// 
    /// <p>This method enables consumers to opt into efficient deleted document iteration when the
    /// underlying implementation supports it (e.g., SparseLiveDocs or DenseLiveDocs).
    /// 
    /// <p>Default implementation returns the {@link LiveDocs} instance if {@link #getLiveDocs()}
    /// implements that interface.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual LiveDocs GetLiveDocsWithDeletedIterator()
    {
        Bits bits = GetLiveDocs();
        return bits is LiveDocs ? (LiveDocs)(bits) : null;
    }

    /// <summary>
    /// Returns the {@link PointValues} used for numeric or spatial searches for the given field, or
    /// null if there are no point fields.
    /// </summary>
    public abstract PointValues GetPointValues(string field);
    /// <summary>
    /// Checks consistency of this reader.
    /// 
    /// <p>Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public abstract void CheckIntegrity();
    /// <summary>
    /// Return metadata about this leaf.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract LeafMetaData GetMetaData();
}