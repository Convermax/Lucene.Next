using Lucene.Index;
using Lucene.Util;
using MultiSortedSetDocValues = Lucene.Index.MultiDocValues.MultiSortedSetDocValues;

namespace Lucene.Facet.SortedSet;

/// <summary>
/// Default implementation of <see cref="SortedSetDocValuesFacetCounts"/>. You must ensure the original
/// <see cref="IndexReader"/> passed to the constructor is not closed whenever you use this class!
/// </summary>
public class DefaultSortedSetDocValuesReaderState : SortedSetDocValuesReaderState
{
    private readonly string field;
    private readonly int valueCount;

    /// <summary>
    /// <see cref="IndexReader"/> passed to the constructor.
    /// </summary>
    private readonly IndexReader reader;

    /// <summary>
    /// There is only ever one cached ordinal map, but storing it in a hash map together with the field
    /// name is convenient. It enables us to have code blocks synchronized on the ordinal map even when
    /// the ordinal map is null and it makes it easy to call to <see cref="Accountables.NamedAccountables{T, TV}(string, IReadOnlyDictionary{T, TV})"/> in <see cref="GetChildResources()"/>.
    /// </summary>
    private readonly Dictionary<string, OrdinalMap> cachedOrdMap = new Dictionary<string, OrdinalMap>();

    private readonly FacetsConfig config;

    /// <summary>
    /// Used for hierarchical dims.
    /// </summary>
    private readonly Dictionary<string, DimTree> prefixToDimTree = new Dictionary<string, DimTree>();

    /// <summary>
    /// Used for flat dims.
    /// </summary>
    private readonly Dictionary<string, OrdRange> prefixToOrdRange = new Dictionary<string, OrdRange>();

    /// <summary>
    /// Creates this with a config, pulling doc values from the default <see cref="FacetsConfig.DefaultIndexFieldName"/>.
    /// </summary>
    public DefaultSortedSetDocValuesReaderState(IndexReader reader, FacetsConfig config) : this(reader, FacetsConfig.DefaultIndexFieldName, config)
    {
    }

    /// <summary>
    /// Creates this, pulling doc values from the specified field.
    /// </summary>
    public DefaultSortedSetDocValuesReaderState(IndexReader reader, string field, FacetsConfig config)
    {
        this.field = Objects.RequireNonNull(field);
        this.reader = Objects.RequireNonNull(reader);
        this.config = Objects.RequireNonNull(config);

        // We need this to create thread-safe MultiSortedSetDV
        // per collector:
        SortedSetDocValues dv = GetDocValues();
        if (dv == null)
        {
            throw new ArgumentException("field \"" + field + "\" was not indexed with SortedSetDocValues");
        }

        if (dv.ValueCount > int.MaxValue)
        {
            throw new ArgumentException("can only handle valueCount < Integer.MAX_VALUE; got " + dv.ValueCount);
        }

        valueCount = (int)dv.ValueCount;

        int ord = 0;
        while (ord != valueCount)
        {
            BytesRef term = dv.LookupOrd(ord);
            string[] components = FacetsConfig.StringToPath(term.Utf8ToString());
            string dim = components[0];
            if (config.GetDimConfig(dim).Hierarchical)
            {
                ord = CreateOneHierarchicalFacetDimState(dv, ord) + 1;
            }
            else
            {
                ord = CreateOneFlatFacetDimState(dv, ord) + 1;
            }
        }
    }

    // returns last ord of dimension
    private int CreateOneHierarchicalFacetDimState(SortedSetDocValues dv, int dimStartOrd)
    {
        IList<bool> hasChildren = new List<bool>();
        IList<int> siblings = new List<int>();

        // stack of paths with unfulfilled siblings
        ArrayDeque<OrdAndComponent> siblingStack = new ArrayDeque<OrdAndComponent>();

        int dimEndOrd = dimStartOrd;

        BytesRef nextTerm = dv.LookupOrd(dimEndOrd);
        string[] nextComponents = FacetsConfig.StringToPath(nextTerm.Utf8ToString());
        string dim = nextComponents[0];

        while (true)
        {
            string[] components = nextComponents;

            int ord = dimEndOrd - dimStartOrd;

            while (siblingStack.IsEmpty == false && siblingStack.Peek().component.Length >= components.Length)
            {
                OrdAndComponent possibleSibling = siblingStack.Pop();
                if (possibleSibling.component.Length == components.Length)
                {
                    // lengths are equal, all non-siblings of equal length will have already been popped off
                    // so this must be sibling
                    siblings[possibleSibling.ord] = ord;
                }
            }

            if (dimEndOrd + 1 == valueCount)
            {
                // current ord needs to be added, can't have children or siblings
                siblings.Add(-1);
                hasChildren.Add(false);
                break;
            }

            nextTerm = dv.LookupOrd(dimEndOrd + 1);
            nextComponents = FacetsConfig.StringToPath(nextTerm.Utf8ToString());

            if (nextComponents[0].Equals(components[0]) == false)
            {
                // current ord needs to be added, can't have children or siblings
                siblings.Add(-1);
                hasChildren.Add(false);
                break;
            }

            if (components.Length < nextComponents.Length)
            {
                // next ord must be a direct child of current ord, this is because we are indexing all
                // ancestral paths
                hasChildren.Add(ord, true);
                // we don't know if this ord has a sibling or where it's sibling could be yet
                siblingStack.Push(new OrdAndComponent(ord, components));
                // we still add INVALID_ORDINAL, which will be replaced if a valid sibling is found
                siblings.Add(ord, InvalidOrdinal);
            }
            else if (components.Length == nextComponents.Length)
            {
                // next ord must be a sibling of current and there are no direct children of current, this
                // is because we
                // are indexing all ancestral paths
                siblings.Add(ord, ord + 1);
                hasChildren.Add(ord, false);
            }
            else
            {
                // components.length > nextComponents.length
                // next ord is neither sibling nor child
                siblings.Add(ord, InvalidOrdinal);
                hasChildren.Add(ord, false);
            }

            dimEndOrd++;
        }

        prefixToDimTree.Put(dim, new DimTree(dimStartOrd, siblings, hasChildren));

        return dimEndOrd;
    }

    // returns last ord of dimension
    private int CreateOneFlatFacetDimState(SortedSetDocValues dv, int dimStartOrd)
    {
        int dimEndOrd = dimStartOrd;

        BytesRef nextTerm = dv.LookupOrd(dimEndOrd);
        string[] nextComponents = FacetsConfig.StringToPath(nextTerm.Utf8ToString());
        // The first entry should always be length 1 or 2 (either just the dim itself if we explicitly
        // indexed it, or the first child):
        if (nextComponents.Length > 2)
        {
            throw new ArgumentException("dimension not configured to handle hierarchical field; got: " + Arrays.ToString(nextComponents) + " " + nextTerm.Utf8ToString());
        }

        string dim = nextComponents[0];

        while (true)
        {
            string[] components = nextComponents;

            if (dimEndOrd + 1 == valueCount)
            {
                break;
            }

            nextTerm = dv.LookupOrd(dimEndOrd + 1);
            nextComponents = FacetsConfig.StringToPath(nextTerm.Utf8ToString());

            if (nextComponents[0].Equals(components[0]) == false)
            {
                break;
            }

            // Each entry should have a length of exactly 2 since the dim is non-hierarchical:
            if (nextComponents.Length != 2)
            {
                throw new ArgumentException("dimension not configured to handle hierarchical field; got: " + Arrays.ToString(nextComponents) + " " + nextTerm.Utf8ToString());
            }

            dimEndOrd++;
        }

        prefixToOrdRange.Put(dim, new OrdRange(dimStartOrd, dimEndOrd));

        return dimEndOrd;
    }

    /// <summary>
    /// Return the memory usage of this object in bytes. Negative values are illegal.
    /// </summary>
    public override long RamBytesUsed
    {
        get
        {
            lock (cachedOrdMap)
            {
                return cachedOrdMap.TryGetValue(this.field, out OrdinalMap map) ? map.RamBytesUsed : 0;
            }
        }
    }

    /// <summary>
    /// Returns nested resources of this class. The result should be a point-in-time snapshot (to avoid
    /// race conditions).
    /// </summary>
    /// <seealso cref="Accountables"/>
    public override ICollection<IAccountable> GetChildResources()
    {
        lock (cachedOrdMap)
        {
            return Accountables.NamedAccountables("DefaultSortedSetDocValuesReaderState", cachedOrdMap);
        }
    }

    public override string ToString()
    {
        return "DefaultSortedSetDocValuesReaderState(field=" + field + " reader=" + Reader + ")";
    }

    /// <summary>
    /// Return top-level doc values.
    /// </summary>
    public override SortedSetDocValues GetDocValues()
    {
        OrdinalMap map = null;
        lock (cachedOrdMap)
        {
            map = cachedOrdMap.GetValueOrDefault(field);
            if (map == null)
            {
                // uncached, or not a multi dv
                SortedSetDocValues dv = MultiDocValues.GetSortedSetValues(Reader, field);
                if (dv is MultiDocValues.MultiSortedSetDocValues multiDv)
                {
                    map = multiDv.Mapping;
                    IndexReader.ICacheHelper cacheHelper = Reader.ReaderCacheHelper;
                    if (cacheHelper != null && map.Owner == cacheHelper.Key)
                    {
                        cachedOrdMap.Put(field, map);
                    }
                }

                return dv;
            }
        }

        if (Asserts.Enabled && !(map != null))
            throw new InvalidOperationException("map!=null");
        int size = Reader.Leaves.Count;
        SortedSetDocValues[] values = new SortedSetDocValues[size];
        int[] starts = new int[size + 1];
        long cost = 0;
        for (int i = 0; i < size; i++)
        {
            LeafReaderContext context = Reader.Leaves[i];
            LeafReader reader = context.Reader;
            FieldInfo fieldInfo = reader.FieldInfos.GetFieldInfo(field);
            if (fieldInfo != null && fieldInfo.DocValuesType != DocValuesType.SortedSet)
            {
                return null;
            }

            SortedSetDocValues v = reader.GetSortedSetDocValues(field);
            if (v == null)
            {
                v = DocValues.EmptySortedSet();
            }

            values[i] = v;
            starts[i] = context.DocBase;
            cost += v.Cost;
        }

        starts[size] = Reader.MaxDoc;
        return new MultiSortedSetDocValues(values, starts, map, cost);
    }

    /// <summary>
    /// Indexed field we are reading.
    /// </summary>
    public override string Field => this.field;

    public override IndexReader Reader => reader;

    /// <summary>
    /// Number of unique labels.
    /// </summary>
    public override int Size => valueCount;

    public override FacetsConfig FacetsConfig => config;

    public override IEnumerable<string> Dims => GetDims();

    private IEnumerable<string> GetDims()
    {
        foreach (string dim in prefixToDimTree.Keys)
        {
            yield return dim;
        }

        foreach (string dim in prefixToOrdRange.Keys)
        {
            yield return dim;
        }
    }

    /* Flat facet operations */

    public override Dictionary<string, OrdRange> PrefixToOrdRange => prefixToOrdRange;

    public override OrdRange GetOrdRange(string dim)
    {
        if (config.GetDimConfig(dim).Hierarchical)
        {
            throw new NotSupportedException("This operation is only supported for flat dimensions");
        }

        return prefixToOrdRange.GetValueOrDefault(dim);
    }

    /* Hierarchical facet operations */

    public override DimTree GetDimTree(string dim)
    {
        if (config.GetDimConfig(dim).Hierarchical == false)
        {
            throw new NotSupportedException("This operation is only supported for hierarchical facets");
        }

        return prefixToDimTree.GetValueOrDefault(dim);
    }

    private sealed class OrdAndComponent
    {
        internal int ord;
        internal string[] component;

        public OrdAndComponent(int ord, string[] component)
        {
            this.ord = ord;
            this.component = component;
        }
    }
}
