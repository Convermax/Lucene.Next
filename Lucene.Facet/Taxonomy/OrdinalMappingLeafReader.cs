using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using DimConfig = Lucene.Facet.FacetsConfig.DimConfig;
using OrdinalMap = Lucene.Facet.Taxonomy.Directories.DirectoryTaxonomyWriter.IOrdinalMap;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// <para>
/// A <see cref="Lucene.Index.FilterLeafReader"/> for updating facets ordinal references, based
/// on an ordinal map. You should use this code in conjunction with merging taxonomies - after you
/// merge taxonomies, you receive an <see cref="OrdinalMap"/> which maps the 'old' ordinals to the 'new'
/// ones. You can use that map to re-map the doc values which contain the facets information
/// (ordinals) either before or while merging the indexes.
/// </para>
/// <para>
/// For re-mapping the ordinals during index merge, do the following:
/// </para>
/// <code>
/// // merge the old taxonomy with the new one.
/// OrdinalMap map = new MemoryOrdinalMap();
/// DirectoryTaxonomyWriter.addTaxonomy(srcTaxoDir, map);
/// int[] ordmap = map.getMap();
///
/// // Add the index and re-map ordinals on the go
/// DirectoryReader reader = DirectoryReader.open(oldDir);
/// IndexWriterConfig conf = new IndexWriterConfig(VER, ANALYZER);
/// IndexWriter writer = new IndexWriter(newDir, conf);
/// List&lt;LeafReaderContext&gt; leaves = reader.leaves();
/// LeafReader wrappedLeaves[] = new LeafReader[leaves.size()];
/// for (int i = 0; i &lt; leaves.size(); i++) {
///   wrappedLeaves[i] = new OrdinalMappingLeafReader(leaves.get(i).reader(), ordmap);
/// }
/// writer.addIndexes(new MultiReader(wrappedLeaves));
/// writer.commit();
/// </code>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class OrdinalMappingLeafReader : FilterLeafReader
{
    private class OrdinalMappingSortedNumericDocValues : FilterSortedNumericDocValues
    {
        private readonly OrdinalMappingLeafReader pclass;
        private readonly IntArrayList currentValues;
        private int currIndex;

        internal OrdinalMappingSortedNumericDocValues(OrdinalMappingLeafReader pclass, SortedNumericDocValues @in) : base(@in)
        {
            this.pclass = pclass;
            currentValues = new IntArrayList(32);
        }

        public override bool AdvanceExact(int target)
        {
            bool result = @in.AdvanceExact(target);
            if (result)
            {
                ReloadValues();
            }

            return result;
        }

        public override int Advance(int target)
        {
            int result = @in.Advance(target);
            if (result != DocIdSetIterator.NoMoreDocs)
            {
                ReloadValues();
            }

            return result;
        }

        public override int NextDoc()
        {
            int result = @in.NextDoc();
            if (result != DocIdSetIterator.NoMoreDocs)
            {
                ReloadValues();
            }

            return result;
        }

        public override int DocValueCount => currentValues.elementsCount;

        private void ReloadValues()
        {
            currIndex = 0;
            currentValues.Clear();
            for (int i = 0; i < @in.DocValueCount; i++)
            {
                int originalOrd = MathUtils.ToIntExact(@in.NextValue());
                currentValues.Add(pclass.ordinalMap[originalOrd]);
            }

            Arrays.Sort(currentValues.buffer, 0, currentValues.elementsCount);
        }

        public override long NextValue()
        {
            if (Asserts.Enabled && !(currIndex < currentValues.Count))
                throw new InvalidOperationException("currIndex<currentValues.Count");
            int actual = currentValues.Get(currIndex);
            currIndex++;
            return actual;
        }
    }

    private readonly int[] ordinalMap;
    private readonly HashSet<string> facetFields;

    /// <summary>
    /// Wraps an LeafReader, mapping ordinals according to the ordinalMap, using the provided <see cref="FacetsConfig"/> which was used to build the wrapped reader.
    /// </summary>
    public OrdinalMappingLeafReader(LeafReader @in, int[] ordinalMap, FacetsConfig srcConfig) : base(@in)
    {
        this.ordinalMap = ordinalMap;
        facetFields = new HashSet<string>();
        foreach (DimConfig dc in srcConfig.DimConfigs.Values)
        {
            facetFields.Add(dc.IndexFieldName);
        }
        // always add the default indexFieldName. This is because FacetsConfig does
        // not explicitly record dimensions that were indexed under the default
        // DimConfig, unless they have a custom DimConfig.
        facetFields.Add(FacetsConfig.DefaultDimConfig.IndexFieldName);
    }

    public override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        SortedNumericDocValues original = @in.GetSortedNumericDocValues(field);
        if (original != null && facetFields.Contains(field))
        {
            // The requested field is a facet ordinals field _and_ it's non-null, so move forward with
            // mapping:
            return new OrdinalMappingSortedNumericDocValues(this, original);
        }
        else
        {
            // The requested field either isn't present (null) or isn't a facet ordinals field. Either
            // way, just return the original:
            return original;
        }
    }

    public override ICacheHelper CoreCacheHelper => null;

    public override ICacheHelper ReaderCacheHelper => null;
}
