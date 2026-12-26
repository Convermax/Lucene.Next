using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using OrdinalMap = Lucene.Facet.Taxonomy.Directories.DirectoryTaxonomyWriter.IOrdinalMap;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Utility methods for merging index and taxonomy directories.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class TaxonomyMergeUtils
{
    private TaxonomyMergeUtils()
    {
    }

    /// <summary>
    /// Merges the given taxonomy and index directories and commits the changes to the given writers.
    /// </summary>
    public static void Merge(Directory srcIndexDir, Directory srcTaxoDir, OrdinalMap map, IndexWriter destIndexWriter, DirectoryTaxonomyWriter destTaxoWriter, FacetsConfig srcConfig)
    {
        // merge the taxonomies
        destTaxoWriter.AddTaxonomy(srcTaxoDir, map);
        int[] ordinalMap = map.Map;
        DirectoryReader reader = DirectoryReader.Open(srcIndexDir);
        try
        {
            IList<LeafReaderContext> leaves = reader.Leaves;
            int numReaders = leaves.Count;
            CodecReader[] wrappedLeaves = new CodecReader[numReaders];
            for (int i = 0; i < numReaders; i++)
            {
                wrappedLeaves[i] = SlowCodecReaderWrapper.Wrap(new OrdinalMappingLeafReader(leaves[i].Reader, ordinalMap, srcConfig));
            }

            destIndexWriter.AddIndexes(wrappedLeaves);

            // commit changes to taxonomy and index respectively.
            destTaxoWriter.Commit();
            destIndexWriter.Commit();
        }
        finally
        {
            reader.Dispose();
        }
    }
}
