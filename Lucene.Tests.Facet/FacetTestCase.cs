using Lucene.Facet.Taxonomy;
using Lucene.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using FacetLabelReader = Lucene.Facet.Taxonomy.TaxonomyFacetLabels.FacetLabelReader;
using MatchingDocs = Lucene.Facet.FacetsCollector.MatchingDocs;

namespace Lucene.Facet;

public abstract class FacetTestCase : LuceneTestCase
{
    public virtual Facets GetTaxonomyFacetCounts(TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector c)
    {
        return GetTaxonomyFacetCounts(taxoReader, config, c, FacetsConfig.DefaultIndexFieldName);
    }

    public virtual Facets GetTaxonomyFacetCounts(TaxonomyReader taxoReader, FacetsConfig config, FacetsCollector c, string indexFieldName)
    {
        return new FastTaxonomyFacetCounts(indexFieldName, taxoReader, config, c);
    }

    /// <summary>
    /// Utility method that uses <see cref="FacetLabelReader"/> to get facet labels for each hit in <see cref="MatchingDocs"/>. The method returns <c>List&lt;List&lt;FacetLabel&gt;&gt;</c> where outer list has one entry
    /// per document and inner list has all <see cref="FacetLabel"/> entries that belong to a document. The
    /// inner list may be empty if no <see cref="FacetLabel"/> are found for a hit.
    /// </summary>
    /// <param name="taxoReader"><see cref="TaxonomyReader"/> used to read taxonomy during search. This instance is
    ///     expected to be open for reading.</param>
    /// <param name="fc"><see cref="FacetsCollector"/> A collector with matching hits.</param>
    /// <param name="dimension">facet dimension for which labels are requested. A null value fetches labels
    ///     for all dimensions.</param>
    /// <returns><c>List&lt;List&lt;FacetLabel&gt;</c> where outer list has one non-null entry per document. and
    ///     inner list contain all <see cref="FacetLabel"/> entries that belong to a document.</returns>
    /// <exception cref="IOException">when a low-level IO issue occurs.</exception>
    public virtual IList<IList<FacetLabel>> GetAllTaxonomyFacetLabels(string dimension, TaxonomyReader taxoReader, FacetsCollector fc)
    {
        IList<IList<FacetLabel>> actualLabels = new List<IList<FacetLabel>>();
        TaxonomyFacetLabels taxoLabels = new TaxonomyFacetLabels(taxoReader, FacetsConfig.DefaultIndexFieldName);
        foreach (MatchingDocs m in fc.GetMatchingDocs())
        {
            FacetLabelReader facetLabelReader = taxoLabels.GetFacetLabelReader(m.Context);
            DocIdSetIterator disi = m.Bits.GetIterator();
            while (disi.NextDoc() != DocIdSetIterator.NoMoreDocs)
            {
                actualLabels.Add(AllFacetLabels(disi.DocID, dimension, facetLabelReader));
            }
        }

        return actualLabels;
    }

    /// <summary>
    /// Utility method to get all facet labels for an input docId and dimension using the supplied
    /// <see cref="FacetLabelReader"/>.
    /// </summary>
    /// <param name="docId">docId for which facet labels are needed.</param>
    /// <param name="dimension">Retain facet labels for supplied dimension only. A null value fetches all
    ///     facet labels.</param>
    /// <param name="facetLabelReader"><see cref="FacetLabelReader"/> instance use to get facet labels for input
    ///     docId.</param>
    /// <returns><c>List&lt;FacetLabel&gt;</c> containing matching facet labels.</returns>
    /// <exception cref="IOException">when a low-level IO issue occurs while reading facet labels.</exception>
    internal virtual IList<FacetLabel> AllFacetLabels(int docId, string dimension, FacetLabelReader facetLabelReader)
    {
        IList<FacetLabel> facetLabels = new List<FacetLabel>();
        FacetLabel facetLabel;
        if (dimension != null)
        {
            for (facetLabel = facetLabelReader.NextFacetLabel(docId, dimension); facetLabel != null;)
            {
                facetLabels.Add(facetLabel);
                facetLabel = facetLabelReader.NextFacetLabel(docId, dimension);
            }
        }
        else
        {
            for (facetLabel = facetLabelReader.NextFacetLabel(docId); facetLabel != null;)
            {
                facetLabels.Add(facetLabel);
                facetLabel = facetLabelReader.NextFacetLabel(docId);
            }
        }

        return facetLabels;
    }

    protected virtual string[] GetRandomTokens(int count)
    {
        string[] tokens = new string[count];
        for (int i = 0; i < tokens.Length; i++)
        {
            tokens[i] = TestUtil.RandomRealisticUnicodeString(Random(), 1, 10);
            // tokens[i] = _TestUtil.randomSimpleString(random(), 1, 10);
        }

        return tokens;
    }

    protected virtual string PickToken(string[] tokens)
    {
        for (int i = 0; i < tokens.Length; i++)
        {
            if (Random().NextBoolean())
            {
                return tokens[i];
            }
        }

        // Move long tail onto first token:
        return tokens[0];
    }

    protected internal class TestDoc
    {
        public string Content;
        public string[] Dims;
        public float Value;
    }

    protected static readonly Lucene.Facet.FacetSets.IFacetSetDecoder DecodeLongs = new LongsFacetSetDecoder();
    protected static readonly Lucene.Facet.FacetSets.IFacetSetDecoder DecodeInts = new IntsFacetSetDecoder();

    private sealed class LongsFacetSetDecoder : Lucene.Facet.FacetSets.IFacetSetDecoder
    {
        public int Decode(BytesRef bytesRef, int start, long[] dest) => Lucene.Facet.FacetSets.IFacetSetDecoder.DecodeLongs(bytesRef, start, dest);
    }

    private sealed class IntsFacetSetDecoder : Lucene.Facet.FacetSets.IFacetSetDecoder
    {
        public int Decode(BytesRef bytesRef, int start, long[] dest) => Lucene.Facet.FacetSets.IFacetSetDecoder.DecodeInts(bytesRef, start, dest);
    }

    protected virtual IList<TestDoc> GetRandomDocs(string[] tokens, int count, int numDims)
    {
        IList<TestDoc> docs = new List<TestDoc>();
        for (int i = 0; i < count; i++)
        {
            TestDoc doc = new TestDoc();
            docs.Add(doc);
            doc.Content = PickToken(tokens);
            doc.Dims = new string[numDims];
            for (int j = 0; j < numDims; j++)
            {
                doc.Dims[j] = PickToken(tokens);
                if (Random().NextInt(10) < 3)
                {
                    break;
                }
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  doc " + i + ": content=" + doc.Content);
                for (int j = 0; j < numDims; j++)
                {
                    if (doc.Dims[j] != null)
                    {
                        JavaSystem.Out.Println("    dim[" + j + "]=" + doc.Dims[j]);
                    }
                }
            }
        }

        return docs;
    }

    protected virtual void SortTies(IList<FacetResult> results)
    {
        foreach (FacetResult result in results)
        {
            SortTies(result.LabelValues);
        }
    }

    protected virtual void SortTies(LabelAndValue[] labelValues)
    {
        double lastValue = -1;
        int numInRow = 0;
        int i = 0;
        while (i <= labelValues.Length)
        {
            if (i < labelValues.Length && labelValues[i].Value.DoubleValue == lastValue)
            {
                numInRow++;
            }
            else
            {
                if (numInRow > 1)
                {
                    Arrays.Sort(labelValues, i - numInRow, i, Comparer<LabelAndValue>.Create((a, b) =>
                    {
                        if (Asserts.Enabled && !(a.Value.DoubleValue == b.Value.DoubleValue))
                            throw new InvalidOperationException("a.Value.DoubleValue==b.Value.DoubleValue");
                        return new BytesRef(a.Label).CompareTo(new BytesRef(b.Label));
                    }));
                }

                numInRow = 1;
                if (i < labelValues.Length)
                {
                    lastValue = labelValues[i].Value.DoubleValue;
                }
            }

            i++;
        }
    }

    protected virtual void SortLabelValues(IList<LabelAndValue> labelValues)
    {
        Collections.Sort(labelValues, Comparer<LabelAndValue>.Create((a, b) =>
        {
            if (a.Value.DoubleValue > b.Value.DoubleValue)
            {
                return -1;
            }
            else if (a.Value.DoubleValue < b.Value.DoubleValue)
            {
                return 1;
            }
            else
            {
                return new BytesRef(a.Label).CompareTo(new BytesRef(b.Label));
            }
        }));
    }

    protected virtual void SortFacetResults(IList<FacetResult> results)
    {
        Collections.Sort(results, Comparer<FacetResult>.Create((a, b) =>
        {
            if (a.Value.DoubleValue > b.Value.DoubleValue)
            {
                return -1;
            }
            else if (b.Value.DoubleValue > a.Value.DoubleValue)
            {
                return 1;
            }
            else
            {
                return string.CompareOrdinal(a.Dim, b.Dim);
            }
        }));
    }

    protected virtual void AssertFloatValuesEquals(IList<FacetResult> a, IList<FacetResult> b)
    {
        AssertEquals(a.Count, b.Count);
        float lastValue = float.PositiveInfinity;
        Dictionary<string, FacetResult> aByDim = new Dictionary<string, FacetResult>();
        for (int i = 0; i < a.Count; i++)
        {
            AssertTrue(a[i].Value.FloatValue <= lastValue);
            lastValue = a[i].Value.FloatValue;
            aByDim.Put(a[i].Dim, a[i]);
        }

        lastValue = float.PositiveInfinity;
        Dictionary<string, FacetResult> bByDim = new Dictionary<string, FacetResult>();
        for (int i = 0; i < b.Count; i++)
        {
            bByDim.Put(b[i].Dim, b[i]);
            AssertTrue(b[i].Value.FloatValue <= lastValue);
            lastValue = b[i].Value.FloatValue;
        }

        foreach (string dim in aByDim.KeySet())
        {
            AssertFloatValuesEquals(aByDim.GetValueOrDefault(dim), bByDim.GetValueOrDefault(dim));
        }
    }

    protected virtual void AssertFloatValuesEquals(FacetResult a, FacetResult b)
    {
        AssertEquals(a.Dim, b.Dim);
        AssertTrue(Arrays.Equals(a.Path, b.Path));
        AssertEquals(a.ChildCount, b.ChildCount);
        AssertNumericValuesEquals(a.Value, b.Value);
        AssertEquals(a.LabelValues.Length, b.LabelValues.Length);
        for (int i = 0; i < a.LabelValues.Length; i++)
        {
            AssertEquals(a.LabelValues[i].Label, b.LabelValues[i].Label);
            AssertNumericValuesEquals(a.LabelValues[i].Value, b.LabelValues[i].Value);
        }
    }

    protected virtual void AssertNumericValuesEquals(Number a, Number b)
    {
        AssertEquals(a.UnderlyingType, b.UnderlyingType);
        if (a.UnderlyingType == typeof(float))
        {
            AssertEquals(a.FloatValue, b.FloatValue, a.FloatValue / 1e5);
        }
        else if (a.UnderlyingType == typeof(double))
        {
            AssertEquals(a.DoubleValue, b.DoubleValue, a.DoubleValue / 1e5);
        }
        else
        {
            AssertEquals(a, b);
        }
    }

    protected virtual void AssertFacetResult(FacetResult result, string expectedDim, string[] expectedPath, int expectedChildCount, Number expectedValue, params LabelAndValue[] expectedChildren)
    {
        AssertEquals(expectedDim, result.Dim);
        AssertArrayEquals(expectedPath, result.Path);
        AssertEquals(expectedChildCount, result.ChildCount);
        AssertNumericValuesEquals(expectedValue, result.Value);
        AssertEquals(expectedChildren.Length, result.LabelValues.Length);
        // assert children equal with no assumption of the children ordering
        AssertTrue(Arrays.AsList(result.LabelValues).ContainsAll(Arrays.AsList(expectedChildren)));
    }

    protected virtual void AssertFacetResult(FacetResult result, string expectedDim, string[] expectedPath, int expectedChildCount, Number expectedValue, Dictionary<string, int> countPerLabel, params LabelAndValue[] expectedChildren)
    {
        AssertFacetResult(result, expectedDim, expectedPath, expectedChildCount, expectedValue, expectedChildren);
        AssertEquals(result.LabelValues.Length, countPerLabel.Count);
        foreach (LabelAndValue lv in result.LabelValues)
        {
            AssertEquals(lv.Count, (int)countPerLabel[lv.Label]);
        }
    }
}
