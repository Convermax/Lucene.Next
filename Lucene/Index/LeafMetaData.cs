using Lucene.Search;

namespace Lucene.Index;

/// <summary>
/// Provides read-only metadata about a leaf.
/// </summary>
/// <param name="createdVersionMajor">the Lucene version that created this index. This can be used to
///     implement backward compatibility on top of the codec API. A return value of <c>6</c>
///     indicates that the created version is unknown.</param>
/// <param name="minVersion">the minimum Lucene version that contributed documents to this index, or <c>null</c> if this information is not available.</param>
/// <param name="sort">the order in which documents from this index are sorted, or <c>null</c> if documents
///     are in no particular order.</param>
/// <param name="hasBlocks">Returns <c>true</c> iff this index contains blocks created with <see cref="IndexWriter.AddDocument(IEnumerable{IIndexableField})"/> or it's corresponding update methods with at least 2 or
///     more documents per call. Note: This property was not recorded before <see cref="Lucene.Util.Version">LUCENE_9_9_0</see> this method will return false for all leaves written before <see cref="Lucene.Util.Version">LUCENE_9_9_0</see></param>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>See <c>IndexWriter.UpdateDocuments(Term, ColumnBatch)</c></para>
/// <para>See <c>IndexWriter.SoftUpdateDocuments(Term, IEnumerable{IEnumerable{IndexableField}}, Field[])</c></para>
/// </remarks>
/// <seealso cref="IndexWriter.AddDocuments(IEnumerable{IEnumerable{IIndexableField}})"/>
public record LeafMetaData(int createdVersionMajor, Version minVersion, Sort sort, bool hasBlocks) : ValidatedRecord
{
    /// <summary>
    /// Expert: Sole constructor. Public for use by custom <see cref="LeafReader"/> impls.
    /// </summary>
    protected override void Validate()
    {
        if (createdVersionMajor > Version.LATEST.major)
        {
            throw new ArgumentException("createdVersionMajor is in the future: " + createdVersionMajor);
        }

        if (createdVersionMajor < 6)
        {
            throw new ArgumentException("createdVersionMajor must be >= 6, got: " + createdVersionMajor);
        }

        if (createdVersionMajor >= 7 && minVersion == null)
        {
            throw new ArgumentException("minVersion must be set when createdVersionMajor is >= 7");
        }
    }
}
