using System.Collections.Concurrent;
using System.Text;
using Lucene.Documents;
using Lucene.Facet.SortedSet;
using Lucene.Facet.Taxonomy;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// Records per-dimension configuration. By default a dimension is flat, single valued and does not
/// require count for the dimension; use the setters in this class to change these settings for each
/// dim.
/// </para>
/// <para>
/// <b>NOTE</b>: this configuration is not saved into the index, but it's vital, and up to the
/// application to ensure, that at search time the provided <c>FacetsConfig</c> matches what was
/// used during indexing.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class FacetsConfig
{
    /// <summary>
    /// Which Lucene field holds the drill-downs and ords (as doc values).
    /// </summary>
    public static readonly string DefaultIndexFieldName = "$facets";

    private readonly ConcurrentDictionary<string, DimConfig> fieldTypes = new ConcurrentDictionary<string, DimConfig>();

    // Used only for best-effort detection of app mixing
    // int/float/bytes in a single indexed field:
    private readonly ConcurrentDictionary<string, string> assocDimTypes = new ConcurrentDictionary<string, string>();

    /// <summary>
    /// Drill down terms indexing option to control whether dimension and sub-path terms should be
    /// indexed.
    /// </summary>
    public enum DrillDownTermsIndexing
    {
        /// <summary>
        /// Index no drill down terms. e.g. for FacetField("a", "foo/bar/baz"), we would index no drill
        /// down terms at all (not even full-path drill down term).
        /// </summary>
        None, /**
     * Index only full-path drill down terms. No dimension nor sub-path indexing. e.g. for {@code
     * FacetField("a", "foo/bar/baz")}, we would only index value "a/foo/bar/baz".
     */ FullPathOnly, /**
     * Index sub-path and full-path drill down terms. No dimension indexing. e.g. for {@code
     * FacetField("a", "foo/bar/baz")}, we would only index values "a/foo", "a/foo/bar", and
     * "a/foo/bar/baz".
     */ AllPathsNoDim, /**
     * Index dimension and full-path drill down terms. No sub-path indexing. e.g. for {@code
     * FacetField("a", "foo/bar/baz")}, we would only index values "a" and "a/foo/bar/baz".
     */ DimensionAndFullPath, /**
     * Index dimension, sub-path and full-path drill down terms. e.g. for FacetField("a",
     * "foo/bar/baz"), we would index all values "a", "a/foo", "a/foo/bar", and "a/foo/bar/baz".
     * This is the default / existing behavior.
     */ All
    }

    /// <summary>
    /// Holds the configuration for one dimension
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public sealed class DimConfig
    {
        /// <summary>
        /// True if this dimension is hierarchical.
        /// </summary>
        public bool Hierarchical;

        /// <summary>
        /// True if this dimension is multi-valued.
        /// </summary>
        public bool MultiValued;

        /// <summary>
        /// True if the count/aggregate for the entire dimension is required, which is unusual (default
        /// is false).
        /// </summary>
        public bool RequireDimCount;

        /// <summary>
        /// Default drill down terms indexing option that index all.
        /// </summary>
        public DrillDownTermsIndexing DrillDownTermsIndexing = DrillDownTermsIndexing.All;

        /// <summary>
        /// Actual field where this dimension's facet labels should be indexed
        /// </summary>
        public string IndexFieldName = DefaultIndexFieldName;

        /// <summary>
        /// Default constructor.
        /// </summary>
        public DimConfig()
        {
        }
    }

    /// <summary>
    /// Default per-dimension configuration.
    /// </summary>
    public static readonly DimConfig DefaultDimConfig = new DimConfig();

    /// <summary>
    /// Default constructor.
    /// </summary>
    public FacetsConfig()
    {
    }

    /// <summary>
    /// Get the default configuration for new dimensions. Useful when the dimension is not known
    /// beforehand and may need different global default settings, like <c>multivalue = true</c>.
    /// </summary>
    /// <returns>The default configuration to be used for dimensions that are not yet set in the <see cref="FacetsConfig"/></returns>
    protected virtual DimConfig GetDefaultDimConfig() => DefaultDimConfig;

    /// <summary>
    /// Get the current configuration for a dimension.
    /// </summary>
    public virtual DimConfig GetDimConfig(string dimName)
    {
        DimConfig dimConfig = fieldTypes.GetValueOrDefault(dimName);
        if (dimConfig == null)
        {
            dimConfig = GetDefaultDimConfig();
        }

        return dimConfig;
    }

    /// <summary>
    /// Returns true if the dimension for provided name has ever been manually configured. The opposite
    /// means that dimension is still valid and <see cref="DefaultDimConfig"/> is being used for it.
    /// </summary>
    public virtual bool IsDimConfigured(string dimName)
    {
        return fieldTypes.GetValueOrDefault(dimName) != null;
    }

    /// <summary>
    /// Pass <c>true</c> if this dimension is hierarchical (has depth &gt; 1 paths).
    /// </summary>
    public virtual void SetHierarchical(string dimName, bool v)
    {
        lock (this)
        {
            DimConfig dimConfig = fieldTypes.GetValueOrDefault(dimName);
            if (dimConfig == null)
            {
                dimConfig = new DimConfig();
                fieldTypes.Put(dimName, dimConfig);
            }

            dimConfig.Hierarchical = v;
        }
    }

    /// <summary>
    /// Pass <c>true</c> if this dimension may have more than one value per document.
    /// </summary>
    public virtual void SetMultiValued(string dimName, bool value)
    {
        lock (this)
        {
            DimConfig dimConfig = fieldTypes.GetValueOrDefault(dimName);
            if (dimConfig == null)
            {
                dimConfig = new DimConfig();
                fieldTypes.Put(dimName, dimConfig);
            }

            dimConfig.MultiValued = value;
        }
    }

    /// <summary>
    /// Pass <c>true</c> if at search time you require accurate counts of the dimension, i.e. how many
    /// hits have this dimension.
    /// </summary>
    public virtual void SetRequireDimCount(string dimName, bool value)
    {
        lock (this)
        {
            DimConfig dimConfig = fieldTypes.GetValueOrDefault(dimName);
            if (dimConfig == null)
            {
                dimConfig = new DimConfig();
                fieldTypes.Put(dimName, dimConfig);
            }

            dimConfig.RequireDimCount = value;
        }
    }

    /// <summary>
    /// Specify which index field name should hold the ordinals for this dimension; this is only used
    /// by the taxonomy based facet methods.
    /// </summary>
    public virtual void SetIndexFieldName(string dimName, string indexFieldName)
    {
        lock (this)
        {
            DimConfig dimConfig = fieldTypes.GetValueOrDefault(dimName);
            if (dimConfig == null)
            {
                dimConfig = new DimConfig();
                fieldTypes.Put(dimName, dimConfig);
            }

            dimConfig.IndexFieldName = indexFieldName;
        }
    }

    /// <summary>
    /// Specify drill down terms option on the field / dimension.
    /// </summary>
    public virtual void SetDrillDownTermsIndexing(string dimName, DrillDownTermsIndexing drillDownTermsIndexing)
    {
        lock (this)
        {
            DimConfig dimConfig = fieldTypes.GetValueOrDefault(dimName);
            if (dimConfig == null)
            {
                dimConfig = new DimConfig();
                fieldTypes.Put(dimName, dimConfig);
            }

            dimConfig.DrillDownTermsIndexing = drillDownTermsIndexing;
        }
    }

    /// <summary>
    /// Returns map of field name to <see cref="DimConfig"/>.
    /// </summary>
    public virtual IDictionary<string, DimConfig> DimConfigs => fieldTypes;

    private static void CheckSeen(HashSet<string> seenDims, string dim)
    {
        if (seenDims.Contains(dim))
        {
            throw new ArgumentException("dimension \"" + dim + "\" is not multiValued, but it appears more than once in this document");
        }

        seenDims.Add(dim);
    }

    /// <summary>
    /// <para>
    /// Translates any added <see cref="FacetField"/>s into normal fields for indexing; only use this version
    /// if you did not add any taxonomy-based fields ( <see cref="FacetField"/> or <see cref="AssociationFacetField"/>).
    /// </para>
    /// <para>
    /// <b>NOTE:</b> you should add the returned document to IndexWriter, not the input one!
    /// </para>
    /// </summary>
    public virtual Document Build(Document doc)
    {
        return Build(null, doc);
    }

    /// <summary>
    /// <para>
    /// Translates any added <see cref="FacetField"/>s into normal fields for indexing.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> you should add the returned document to IndexWriter, not the input one!
    /// </para>
    /// </summary>
    public virtual Document Build(ITaxonomyWriter taxoWriter, Document doc)
    {
        // Find all FacetFields, collated by the actual field:
        Dictionary<string, IList<FacetField>> byField = new Dictionary<string, IList<FacetField>>();

        // ... and also all SortedSetDocValuesFacetFields:
        Dictionary<string, IList<SortedSetDocValuesFacetField>> dvByField = new Dictionary<string, IList<SortedSetDocValuesFacetField>>();

        // ... and also all AssociationFacetFields
        Dictionary<string, IList<AssociationFacetField>> assocByField = new Dictionary<string, IList<AssociationFacetField>>();

        HashSet<string> seenDims = new HashSet<string>();

        foreach (IIndexableField field in doc)
        {
            if (field.FieldType == FacetField.Type)
            {
                FacetField facetField = (FacetField)field;
                FacetsConfig.DimConfig dimConfig = GetDimConfig(facetField.Dim);
                if (dimConfig.MultiValued == false)
                {
                    CheckSeen(seenDims, facetField.Dim);
                }

                string indexFieldName = dimConfig.IndexFieldName;
                IList<FacetField> fields = byField.ComputeIfAbsent(indexFieldName, _ => new List<FacetField>());
                fields.Add(facetField);
            }

            if (field.FieldType == SortedSetDocValuesFacetField.Type)
            {
                SortedSetDocValuesFacetField facetField = (SortedSetDocValuesFacetField)field;
                FacetsConfig.DimConfig dimConfig = GetDimConfig(facetField.Dim);
                if (dimConfig.MultiValued == false)
                {
                    CheckSeen(seenDims, facetField.Dim);
                }

                string indexFieldName = dimConfig.IndexFieldName;
                IList<SortedSetDocValuesFacetField> fields = dvByField.ComputeIfAbsent(indexFieldName, _ => new List<SortedSetDocValuesFacetField>());
                fields.Add(facetField);
            }

            if (field.FieldType == AssociationFacetField.Type)
            {
                AssociationFacetField facetField = (AssociationFacetField)field;
                FacetsConfig.DimConfig dimConfig = GetDimConfig(facetField.Dim);
                if (dimConfig.MultiValued == false)
                {
                    CheckSeen(seenDims, facetField.Dim);
                }

                if (dimConfig.Hierarchical)
                {
                    throw new ArgumentException("AssociationFacetField cannot be hierarchical (dim=\"" + facetField.Dim + "\")");
                }

                if (dimConfig.RequireDimCount)
                {
                    throw new ArgumentException("AssociationFacetField cannot requireDimCount (dim=\"" + facetField.Dim + "\")");
                }

                string indexFieldName = dimConfig.IndexFieldName;
                IList<AssociationFacetField> fields = assocByField.ComputeIfAbsent(indexFieldName, _ => new List<AssociationFacetField>());
                fields.Add(facetField);

                // Best effort: detect mis-matched types in same
                // indexed field:
                string type;
                if (facetField is IntAssociationFacetField)
                {
                    type = "int";
                }
                else if (facetField is FloatAssociationFacetField)
                {
                    type = "float";
                }
                else
                {
                    type = "bytes";
                }
                // NOTE: not thread safe, but this is just best effort:
                string curType = assocDimTypes.GetValueOrDefault(indexFieldName);
                if (curType == null)
                {
                    assocDimTypes.Put(indexFieldName, type);
                }
                else if (!curType.Equals(type))
                {
                    throw new ArgumentException("mixing incompatible types of AssociationFacetField (" + curType + " and " + type + ") in indexed field \"" + indexFieldName + "\"; use FacetsConfig to change the indexFieldName for each dimension");
                }
            }
        }

        Document result = new Document();

        ProcessFacetFields(taxoWriter, byField, result);
        ProcessSSDVFacetFields(dvByField, result);
        ProcessAssocFacetFields(taxoWriter, assocByField, result);

        foreach (IIndexableField field in doc.Fields)
        {
            IIndexableFieldType ft = field.FieldType;
            if (ft != FacetField.Type && ft != SortedSetDocValuesFacetField.Type && ft != AssociationFacetField.Type)
            {
                result.Add(field);
            }
        }

        return result;
    }

    private void ProcessFacetFields(ITaxonomyWriter taxoWriter, Dictionary<string, IList<FacetField>> byField, Document doc)
    {
        foreach (KeyValuePair<string, IList<FacetField>> ent in byField.GetEntrySet())
        {
            string indexFieldName = ent.Key;

            IntsRefBuilder ordinals = new IntsRefBuilder();
            foreach (FacetField facetField in ent.Value)
            {
                FacetsConfig.DimConfig dimConfig = GetDimConfig(facetField.Dim);
                if (facetField.Path.Length > 1 && dimConfig.Hierarchical == false)
                {
                    throw new ArgumentException("dimension \"" + facetField.Dim + "\" is not hierarchical yet has " + facetField.Path.Length + " components");
                }

                FacetLabel facetLabel = new FacetLabel(facetField.Dim, facetField.Path);

                CheckTaxoWriter(taxoWriter);
                int ordinal = taxoWriter.AddCategory(facetLabel);
                ordinals.Append(ordinal);

                if (dimConfig.MultiValued && (dimConfig.Hierarchical || dimConfig.RequireDimCount))
                {
                    // Add all parents too:
                    int parent = taxoWriter.GetParent(ordinal);
                    while (parent > 0)
                    {
                        ordinals.Append(parent);
                        parent = taxoWriter.GetParent(parent);
                    }

                    if (dimConfig.RequireDimCount == false)
                    {
                        // Remove last (dimension) ord:
                        ordinals.Length = ordinals.Length - 1;
                    }
                }

                IndexDrillDownTerms(doc, indexFieldName, dimConfig, facetLabel);
            }

            // Dedupe and encode the ordinals. It's not important that we sort here
            // (SortedNumericDocValuesField will handle this internally), but we
            // sort to identify dups (since SNDVF doesn't dedupe):
            IntsRef ords = ordinals.Get();
            Arrays.Sort(ords.Ints, ords.Offset, ords.Offset + ords.Length);
            int prev = -1;
            for (int i = 0; i < ords.Length; i++)
            {
                int ord = ords.Ints[ords.Offset + i];
                if (ord > prev)
                {
                    doc.Add(new SortedNumericDocValuesField(indexFieldName, ord));
                    prev = ord;
                }
            }
        }
    }

    private void IndexDrillDownTerms(Document doc, string indexFieldName, DimConfig dimConfig, FacetLabel facetLabel)
    {
        if (dimConfig.DrillDownTermsIndexing != DrillDownTermsIndexing.None)
        {
            // index full-path drill down term
            doc.Add(new StringField(indexFieldName, PathToString(facetLabel.Components, facetLabel.Length), Field.Store.No));

            switch (dimConfig.DrillDownTermsIndexing)
            {
                case DrillDownTermsIndexing.None:
                case DrillDownTermsIndexing.FullPathOnly:
                    // these two cases are already handled above
                    break;
                case DrillDownTermsIndexing.DimensionAndFullPath:
                    doc.Add(new StringField(indexFieldName, PathToString(facetLabel.Components, 1), Field.Store.No));
                    break;
                case DrillDownTermsIndexing.AllPathsNoDim:
                    for (int i = 2; i < facetLabel.Length; i++)
                    {
                        doc.Add(new StringField(indexFieldName, PathToString(facetLabel.Components, i), Field.Store.No));
                    }

                    break;
                case DrillDownTermsIndexing.All:
                    for (int i = 1; i < facetLabel.Length; i++)
                    {
                        doc.Add(new StringField(indexFieldName, PathToString(facetLabel.Components, i), Field.Store.No));
                    }

                    break;
                default:
                    throw new InvalidOperationException("Drill down term indexing option " + dimConfig.DrillDownTermsIndexing + " is not supported.");
            }
        }
    }

    private void ProcessSSDVFacetFields(Dictionary<string, IList<SortedSetDocValuesFacetField>> byField, Document doc)
    {
        foreach (KeyValuePair<string, IList<SortedSetDocValuesFacetField>> ent in byField.GetEntrySet())
        {
            string indexFieldName = ent.Key;

            foreach (SortedSetDocValuesFacetField facetField in ent.Value)
            {
                FacetLabel facetLabel = new FacetLabel(facetField.Dim, facetField.Path);
                DimConfig dimConfig = GetDimConfig(facetField.Dim);

                // For facet counts:
                if (dimConfig.Hierarchical)
                {
                    // Index each member of the path explicitly. This is required for hierarchical counting
                    // to work properly since we need to ensure every unique path has a corresponding ordinal
                    // in the SSDV field:
                    for (int i = 0; i < facetLabel.Length; i++)
                    {
                        string fullPath = PathToString(facetLabel.Components, i + 1);
                        doc.Add(new SortedSetDocValuesField(indexFieldName, new BytesRef(fullPath)));
                    }
                }
                else
                {
                    if (facetLabel.Length != 2)
                    {
                        throw new ArgumentException("dimension \"" + facetField.Dim + "\" is not hierarchical yet has " + facetField.Path.Length + " components");
                    }

                    if (dimConfig.MultiValued && dimConfig.RequireDimCount)
                    {
                        // If non-hierarchical but multi-valued and requiring dim count, make sure to
                        // explicitly index the dimension so we can get accurate counts for it:
                        doc.Add(new SortedSetDocValuesField(indexFieldName, new BytesRef(facetField.Dim)));
                    }

                    string fullPath = PathToString(facetLabel.Components, facetLabel.Length);
                    doc.Add(new SortedSetDocValuesField(indexFieldName, new BytesRef(fullPath)));
                }

                // For drill-down:
                IndexDrillDownTerms(doc, indexFieldName, dimConfig, facetLabel);
            }
        }
    }

    private void ProcessAssocFacetFields(ITaxonomyWriter taxoWriter, Dictionary<string, IList<AssociationFacetField>> byField, Document doc)
    {
        foreach (KeyValuePair<string, IList<AssociationFacetField>> ent in byField.GetEntrySet())
        {
            byte[] bytes = new byte[16];
            int upto = 0;
            string indexFieldName = ent.Key;
            foreach (AssociationFacetField field in ent.Value)
            {
                // NOTE: we don't add parents for associations
                CheckTaxoWriter(taxoWriter);
                FacetLabel facetLabel = new FacetLabel(field.Dim, field.Path);
                int ordinal = taxoWriter.AddCategory(facetLabel);
                if (upto + 4 > bytes.Length)
                {
                    bytes = ArrayUtil.Grow(bytes, upto + 4);
                }
                // big-endian:
                BitUtil.VhBeInt.Set(bytes, upto, ordinal);
                upto += 4;
                if (upto + field.Assoc.Length > bytes.Length)
                {
                    bytes = ArrayUtil.Grow(bytes, upto + field.Assoc.Length);
                }

                Array.Copy(field.Assoc.Bytes, field.Assoc.Offset, bytes, upto, field.Assoc.Length);
                upto += field.Assoc.Length;

                IndexDrillDownTerms(doc, indexFieldName, GetDimConfig(field.Dim), facetLabel);
            }

            doc.Add(new BinaryDocValuesField(indexFieldName, new BytesRef(bytes, 0, upto)));
        }
    }

    private void CheckTaxoWriter(ITaxonomyWriter taxoWriter)
    {
        if (taxoWriter == null)
        {
            throw new InvalidOperationException("a non-null TaxonomyWriter must be provided when indexing FacetField or AssociationFacetField");
        }
    }

    /// <summary>
    /// Character used to join the category path components together into a single drill down term for
    /// indexing. Applications and unit-tests can reference this for creating their own drill-down
    /// terms, or use existing APIs (for example, <see cref="PathToString(string, string[])"/>).
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static readonly char DelimChar = '\u001F';

    // Escapes any occurrence of the path component inside the label:
    private static readonly char EscapeChar = '\u001E';

    /// <summary>
    /// Turns a dim + path into an encoded string.
    /// </summary>
    public static string PathToString(string dim, params string[] path)
    {
        string[] fullPath = new string[1 + path.Length];
        fullPath[0] = dim;
        Array.Copy(path, 0, fullPath, 1, path.Length);
        return PathToString(fullPath, fullPath.Length);
    }

    /// <summary>
    /// Turns a dim + path into an encoded string.
    /// </summary>
    public static string PathToString(string[] path)
    {
        return PathToString(path, path.Length);
    }

    /// <summary>
    /// Turns the first <c>length</c> elements of <c>path</c> into an encoded string.
    /// </summary>
    public static string PathToString(string[] path, int length)
    {
        if (length == 0)
        {
            return "";
        }

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < length; i++)
        {
            string s = path[i];
            if (s.Length == 0)
            {
                throw new ArgumentException("each path component must have length > 0 (got: \"\")");
            }

            int numChars = s.Length;
            for (int j = 0; j < numChars; j++)
            {
                char ch = s.CharAt(j);
                if (ch == DelimChar || ch == EscapeChar)
                {
                    sb.Append(EscapeChar);
                }

                sb.Append(ch);
            }

            sb.Append(DelimChar);
        }

        // Trim off last DELIM_CHAR:
        sb.Length = sb.Length - 1;
        return sb.ToString();
    }

    /// <summary>
    /// Turns an encoded string (from a previous call to <see cref="PathToString(string, string[])"/>) back into the original
    /// <c>String[]</c>.
    /// </summary>
    public static string[] StringToPath(string s)
    {
        IList<string> parts = new List<string>();
        int length = s.Length;
        if (length == 0)
        {
            return new string[0];
        }

        char[] buffer = new char[length];

        int upto = 0;
        bool lastEscape = false;
        for (int i = 0; i < length; i++)
        {
            char ch = s.CharAt(i);
            if (lastEscape)
            {
                buffer[upto++] = ch;
                lastEscape = false;
            }
            else if (ch == EscapeChar)
            {
                lastEscape = true;
            }
            else if (ch == DelimChar)
            {
                parts.Add(new string(buffer, 0, upto));
                upto = 0;
            }
            else
            {
                buffer[upto++] = ch;
            }
        }

        parts.Add(new string(buffer, 0, upto));
        if (Asserts.Enabled && !(!lastEscape))
            throw new InvalidOperationException("!lastEscape");
        return parts.ToArray();
    }
}
