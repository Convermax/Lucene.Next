using Lucene.Documents;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy.Directories;

/// <summary>
/// Use this <see cref="Lucene.Facet.Taxonomy.ITaxonomyWriter"/> to append arbitrary fields to
/// the ordinal documents in the taxonomy. To update the custom data added to the docs, it is
/// required to <see cref="ReindexWithNewOrdinalData(Action{FacetLabel, Document})"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ReindexingEnrichedDirectoryTaxonomyWriter : DirectoryTaxonomyWriter
{
    private Action<FacetLabel, Document> ordinalDataAppender;

    /// <summary>
    /// Create a taxonomy writer that will allow editing the ordinal docs before indexing them.
    /// </summary>
    public ReindexingEnrichedDirectoryTaxonomyWriter(Directory d, Action<FacetLabel, Document> ordinalDataAppender) : base(d)
    {
        this.ordinalDataAppender = ordinalDataAppender;
    }

    /// <summary>
    /// Add fields specified by the <see cref="ordinalDataAppender"/> to the provided <see cref="Document"/>.
    /// </summary>
    protected override void EnrichOrdinalDocument(Document d, FacetLabel categoryPath)
    {
        if (ordinalDataAppender != null)
        {
            ordinalDataAppender(categoryPath, d);
        }
    }

    /// <summary>
    /// Make a list of all labels in the taxonomy. The index of each label in this list is the ordinal
    /// which corresponds to it.
    /// </summary>
    private IList<FacetLabel> RecordPathsInOrder(Directory d)
    {
        IList<FacetLabel> paths = new List<FacetLabel>();

        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(d);
        IndexReader taxoIndexReader = taxoReader.InternalIndexReader;

        foreach (LeafReaderContext ctx in taxoIndexReader.Leaves)
        {
            LeafReader leafReader = ctx.Reader;
            int[] ordinals = new int[leafReader.MaxDoc];
            for (int i = 0; i < ordinals.Length; i++)
            {
                ordinals[i] = ctx.DocBase + i;
            }

            FacetLabel[] labels = taxoReader.GetBulkPath(ordinals);
            foreach (FacetLabel label in labels)
            {
                paths.Add(label);
            }
        }

        IOUtils.Dispose(taxoReader);
        return paths;
    }

    /// <summary>
    /// Delete the existing taxonomy index and recreate it using new ordinal data. The ordinals
    /// themselves will be preserved, so the caller does not need to update references to them in the
    /// main index.
    /// </summary>
    public virtual void ReindexWithNewOrdinalData(Action<FacetLabel, Document> ordinalDataAppender)
    {
        lock (this)
        {
            EnsureOpen();
            this.ordinalDataAppender = ordinalDataAppender;
            Directory d = Directory;

            // Record paths in order.
            IList<FacetLabel> ordinalToPath = RecordPathsInOrder(d);

            // Delete old taxonomy files.
            DeleteAll();

            // Index paths in order - they will use the new appender.
            foreach (FacetLabel categoryPath in ordinalToPath)
            {
                AddCategory(categoryPath);
            }

            Commit();
        }
    }
}
