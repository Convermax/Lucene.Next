using Lucene.Index;
using static Lucene.Facet.Taxonomy.TaxonomyReader;

namespace Lucene.Facet.Taxonomy;

/// <summary>
/// Utility class to easily retrieve previously indexed facet labels, allowing you to skip also
/// adding stored fields for these values, reducing your index size.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TaxonomyFacetLabels
{
    /// <summary>
    /// <c>TaxonomyReader</c> provided to the constructor
    /// </summary>
    private readonly TaxonomyReader taxoReader;

    /// <summary>
    /// field storing the taxonomy ordinals
    /// </summary>
    private readonly string indexFieldName;

    /// <summary>
    /// Sole constructor. Do not close the provided <see cref="TaxonomyReader"/> while still using this
    /// instance!
    /// </summary>
    public TaxonomyFacetLabels(TaxonomyReader taxoReader, string indexFieldName)
    {
        this.taxoReader = taxoReader;
        this.indexFieldName = indexFieldName;
    }

    /// <summary>
    /// <para>
    /// Create and return an instance of <see cref="FacetLabelReader"/> to retrieve facet labels for multiple
    /// documents and (optionally) for a specific dimension. You must create this per-segment, and then
    /// step through all hits, in order, for that segment.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: This class is not thread-safe, so you must use a new instance of this class for
    /// each thread.
    /// </para>
    /// </summary>
    /// <param name="readerContext">LeafReaderContext used to access the <c>BinaryDocValues</c> facet field</param>
    /// <returns>an instance of <see cref="FacetLabelReader"/></returns>
    /// <exception cref="IOException">when a low-level IO issue occurs</exception>
    public virtual FacetLabelReader GetFacetLabelReader(LeafReaderContext readerContext)
    {
        SortedNumericDocValues ordinalValues = DocValues.GetSortedNumeric(readerContext.Reader, indexFieldName);
        if (ordinalValues == null)
        {
            ordinalValues = DocValues.EmptySortedNumeric();
        }

        return new FacetLabelReader(this, ordinalValues);
    }

    /// <summary>
    /// Utility class to retrieve facet labels for multiple documents.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public class FacetLabelReader
    {
        private readonly TaxonomyFacetLabels pclass;
        /// <summary>
        /// By default, we store taxonomy ordinals in SortedNumericDocValues field
        /// </summary>
        private readonly SortedNumericDocValues ordinalValues;

        private int currentDocId = -1;
        private bool currentDocHasValues;
        private int currentPos;
        private int currentDocOrdinalCount;

        // Lazily set when nextFacetLabel(int docId, String facetDimension) is first called
        private ParallelTaxonomyArrays.IntArray parents;

        /// <summary>
        /// Construct from a specified <see cref="SortedNumericDocValues"/> field.
        /// </summary>
        internal FacetLabelReader(TaxonomyFacetLabels pclass, SortedNumericDocValues ordinalValues)
        {
            this.pclass = pclass;
            this.ordinalValues = ordinalValues;
        }

        /// <summary>
        /// <para>
        /// Retrieves the next <see cref="FacetLabel"/> for the specified <c>docId</c>, or <c>null</c> if
        /// there are no more. This method has state: if the provided <c>docId</c> is the same as the
        /// previous invocation, it returns the next <see cref="FacetLabel"/> for that document. Otherwise, it
        /// advances to the new <c>docId</c> and provides the first <see cref="FacetLabel"/> for that
        /// document, or <c>null</c> if that document has no indexed facets. Each new <c>docId</c> must
        /// be in strictly monotonic (increasing) order.
        /// </para>
        /// <para>
        /// <b>NOTE</b>: The returned FacetLabels may not be in the same order in which they were
        /// indexed
        /// </para>
        /// </summary>
        /// <param name="docId">input docId provided in monotonic (non-decreasing) order</param>
        /// <returns>the first or next <see cref="FacetLabel"/>, or <c>null</c> if there are no more</returns>
        /// <exception cref="IOException">when a low-level IO issue occurs</exception>
        /// <exception cref="ArgumentException">if docId provided is less than docId supplied in an earlier
        ///     invocation</exception>
        public virtual FacetLabel NextFacetLabel(int docId)
        {
            if (currentDocId != docId)
            {
                if (docId < currentDocId)
                {
                    throw new ArgumentException("docs out of order: previous docId=" + currentDocId + " current docId=" + docId);
                }

                currentDocId = docId;

                currentDocHasValues = ordinalValues.AdvanceExact(docId);
                if (currentDocHasValues)
                {
                    currentDocOrdinalCount = ordinalValues.DocValueCount;
                    currentPos = 0;
                }
            }

            if (currentDocHasValues == false)
            {
                return null;
            }

            if (Asserts.Enabled && !(currentPos <= currentDocOrdinalCount))
                throw new InvalidOperationException("currentPos<=currentDocOrdinalCount");
            if (currentPos == currentDocOrdinalCount)
            {
                return null;
            }

            int ord = (int)ordinalValues.NextValue();
            currentPos++;

            return pclass.taxoReader.GetPath(ord);
        }

        private bool IsDescendant(int ord, int ancestorOrd)
        {
            while (ord != InvalidOrdinal && ord != RootOrdinal)
            {
                if (parents.Get(ord) == ancestorOrd)
                {
                    return true;
                }

                ord = parents.Get(ord);
            }

            return false;
        }

        /// <summary>
        /// <para>
        /// Retrieves the next <see cref="FacetLabel"/> for the specified <c>docId</c> under the requested
        /// <c>facetDimension</c>, or <c>null</c> if there are no more. This method has state: if the
        /// provided <c>docId</c> is the same as the previous invocation, it returns the next <see cref="FacetLabel"/> for that document. Otherwise, it advances to the new <c>docId</c> and provides
        /// the first <see cref="FacetLabel"/> for that document, or <c>null</c> if that document has no
        /// indexed facets. Each new <c>docId</c> must be in strictly monotonic (increasing) order.
        /// </para>
        /// <para>
        /// <b>NOTE</b>: This method loads the <c>int[] parents</c> array from the taxonomy index.
        /// The returned FacetLabels may not be in the same order in which they were indexed.
        /// </para>
        /// </summary>
        /// <param name="docId">input docId provided in non-decreasing order</param>
        /// <returns>the first or next <see cref="FacetLabel"/>, or <c>null</c> if there are no more</returns>
        /// <exception cref="IOException">if <see cref="TaxonomyReader"/> has problems getting path for an ordinal</exception>
        /// <exception cref="ArgumentException">if docId provided is less than docId supplied in an earlier
        ///     invocation</exception>
        /// <exception cref="ArgumentException">if facetDimension is null</exception>
        public virtual FacetLabel NextFacetLabel(int docId, string facetDimension)
        {
            if (facetDimension == null)
            {
                throw new ArgumentException("Input facet dimension cannot be null");
            }

            int parentOrd = pclass.taxoReader.GetOrdinal(new FacetLabel(facetDimension));
            if (parentOrd == InvalidOrdinal)
            {
                throw new ArgumentException("Category ordinal not found for facet dimension: " + facetDimension);
            }

            if (currentDocId != docId)
            {
                if (docId < currentDocId)
                {
                    throw new ArgumentException("docs out of order: previous docId=" + currentDocId + " current docId=" + docId);
                }

                currentDocId = docId;

                currentDocHasValues = ordinalValues.AdvanceExact(docId);
                if (currentDocHasValues)
                {
                    currentDocOrdinalCount = ordinalValues.DocValueCount;
                    currentPos = 0;
                }
            }

            if (currentDocHasValues == false)
            {
                return null;
            }

            if (Asserts.Enabled && !(currentPos <= currentDocOrdinalCount))
                throw new InvalidOperationException("currentPos<=currentDocOrdinalCount");
            if (currentPos == currentDocOrdinalCount)
            {
                return null;
            }

            if (parents == null)
            {
                parents = pclass.taxoReader.ParallelTaxonomyArrays.Parents();
            }

            do
            {
                int ord = (int)ordinalValues.NextValue();
                currentPos++;
                if (IsDescendant(ord, parentOrd) == true)
                {
                    return pclass.taxoReader.GetPath(ord);
                }
            }
            while (currentPos < currentDocOrdinalCount);

            return null;
        }
    }
}
