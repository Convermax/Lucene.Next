using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Suggest.Analyzing;

// TODO:
// - allow to use the search score

/// <summary>
/// Extension of the AnalyzingInfixSuggester which transforms the weight after search to take into
/// account the position of the searched term into the indexed text. Please note that it increases
/// the number of elements searched and applies the ponderation after. It might be costly for long
/// suggestions.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BlendedInfixSuggester : AnalyzingInfixSuggester
{
    /// <summary>
    /// Coefficient used for linear blending
    /// </summary>
    protected static readonly double LinearCoef = 0.10;

    private double exponent = 2.0;

    /// <summary>
    /// Default factor
    /// </summary>
    public static readonly int DefaultNumFactor = 10;

    /// <summary>
    /// Factor to multiply the number of searched elements
    /// </summary>
    private readonly int numFactor;

    /// <summary>
    /// Type of blender used by the suggester
    /// </summary>
    private readonly BlenderType blenderType;

    /// <summary>
    /// The different types of blender.
    /// </summary>
    public enum BlenderType
    {
        /// <summary>
        /// Application dependent; override <see cref="CalculateCoefficient"/> to compute it.
        /// </summary>
        Custom, /** weight*(1 - 0.10*position) */ PositionLinear, /** weight/(1+position) */ PositionReciprocal, /** weight/pow(1+position, exponent) */ PositionExponentialReciprocal /* TODO: */  /* SCORE */
    }

    /// <summary>
    /// Create a new instance, loading from a previously built directory, if it exists.
    /// </summary>
    public BlendedInfixSuggester(Directory dir, Analyzer analyzer) : base(dir, analyzer)
    {
        this.blenderType = BlenderType.PositionLinear;
        this.numFactor = DefaultNumFactor;
    }

    /// <summary>
    /// Create a new instance, loading from a previously built directory, if it exists.
    /// </summary>
    /// <param name="blenderType">Type of blending strategy, see BlenderType for more precisions</param>
    /// <param name="numFactor">Factor to multiply the number of searched elements before ponderate</param>
    /// <param name="commitOnBuild">Call commit after the index has finished building. This would persist the
    ///     suggester index to disk and future instances of this suggester can use this pre-built
    ///     dictionary.</param>
    /// <exception cref="IOException">If there are problems opening the underlying Lucene index.</exception>
    public BlendedInfixSuggester(Directory dir, Analyzer indexAnalyzer, Analyzer queryAnalyzer, int minPrefixChars, BlenderType blenderType, int numFactor, bool commitOnBuild) : base(dir, indexAnalyzer, queryAnalyzer, minPrefixChars, commitOnBuild)
    {
        this.blenderType = blenderType;
        this.numFactor = numFactor;
    }

    /// <summary>
    /// Create a new instance, loading from a previously built directory, if it exists.
    /// </summary>
    /// <param name="blenderType">Type of blending strategy, see BlenderType for more precisions</param>
    /// <param name="numFactor">Factor to multiply the number of searched elements before ponderate</param>
    /// <param name="exponent">exponent used only when blenderType is
    ///     BlenderType.POSITION_EXPONENTIAL_RECIPROCAL</param>
    /// <param name="commitOnBuild">Call commit after the index has finished building. This would persist the
    ///     suggester index to disk and future instances of this suggester can use this pre-built
    ///     dictionary.</param>
    /// <param name="allTermsRequired">All terms in the suggest query must be matched.</param>
    /// <param name="highlight">Highlight suggest query in suggestions.</param>
    /// <exception cref="IOException">If there are problems opening the underlying Lucene index.</exception>
    public BlendedInfixSuggester(Directory dir, Analyzer indexAnalyzer, Analyzer queryAnalyzer, int minPrefixChars, BlenderType blenderType, int numFactor, double? exponent, bool commitOnBuild, bool allTermsRequired, bool highlight) : base(dir, indexAnalyzer, queryAnalyzer, minPrefixChars, commitOnBuild, allTermsRequired, highlight)
    {
        this.blenderType = blenderType;
        this.numFactor = numFactor;
        if (exponent != null)
        {
            this.exponent = exponent.Value;
        }
    }

    public override IList<Lookup.LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, bool onlyMorePopular, int num)
    {
        // Don't * numFactor here since we do it down below, once, in the call chain:
        return base.DoLookup(key, contexts, onlyMorePopular, num);
    }

    public override IList<Lookup.LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, int num, bool allTermsRequired, bool doHighlight)
    {
        // Don't * numFactor here since we do it down below, once, in the call chain:
        return base.DoLookup(key, contexts, num, allTermsRequired, doHighlight);
    }

    public override IList<Lookup.LookupResult> DoLookup(string key, Dictionary<BytesRef, Occur> contextInfo, int num, bool allTermsRequired, bool doHighlight)
    {
        // Don't * numFactor here since we do it down below, once, in the call chain:
        return base.DoLookup(key, contextInfo, num, allTermsRequired, doHighlight);
    }

    public override IList<Lookup.LookupResult> DoLookup(string key, BooleanQuery contextQuery, int num, bool allTermsRequired, bool doHighlight)
    {
        /* We need to do num * numFactor here only because it is the last call in the lookup chain */
        return base.DoLookup(key, contextQuery, num * numFactor, allTermsRequired, doHighlight);
    }

    protected override FieldType TextFieldType
    {
        get
        {
            FieldType ft = new FieldType(TextField.TypeNotStored);
            ft.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
            ft.StoreTermVectors = true;
            ft.StoreTermVectorPositions = true;
            ft.OmitNorms = true;
            return ft;
        }
    }

    protected override IList<Lookup.LookupResult> CreateResults(IndexSearcher searcher, TopFieldDocs hits, int num, string key, bool doHighlight, HashSet<string> matchedTokens, string prefixToken)
    {
        TreeSet<Lookup.LookupResult> results = new TreeSet<Lookup.LookupResult>(LookupComp);

        // we reduce the num to the one initially requested
        int actualNum = num / numFactor;

        TermVectors termVectors = searcher.IndexReader.GetTermVectors();
        for (int i = 0; i < hits.ScoreDocs.Length; i++)
        {
            FieldDoc fd = (FieldDoc)hits.ScoreDocs[i];

            BinaryDocValues textDV = MultiDocValues.GetBinaryValues(searcher.IndexReader, TextFieldName);
            if (Asserts.Enabled && !(textDV != null))
                throw new InvalidOperationException("textDV!=null");

            textDV.Advance(fd.Doc);
            string text = textDV.BinaryValue.Utf8ToString();
            long weight = (long)fd.Fields.GetValue(0);

            // This will just be null if app didn't pass payloads to build():
            // TODO: maybe just stored fields?  they compress...
            BinaryDocValues payloadsDV = MultiDocValues.GetBinaryValues(searcher.IndexReader, "payloads");

            BytesRef payload;
            if (payloadsDV != null)
            {
                if (payloadsDV.Advance(fd.Doc) == fd.Doc)
                {
                    payload = BytesRef.DeepCopyOf(payloadsDV.BinaryValue);
                }
                else
                {
                    payload = new BytesRef(BytesRef.EmptyBytes);
                }
            }
            else
            {
                payload = null;
            }

            double coefficient;
            if (text.StartsWith(key.ToString(), StringComparison.Ordinal))
            {
                // if hit starts with the key, we don't change the score
                coefficient = 1;
            }
            else
            {
                coefficient = CreateCoefficient(termVectors, fd.Doc, matchedTokens, prefixToken);
            }

            if (weight == 0)
            {
                weight = 1;
            }

            if (weight < 1 / LinearCoef && weight > -1 / LinearCoef)
            {
                weight = (long)(weight * (1 / LinearCoef));
            }

            long score = (long)(weight * coefficient);

            LookupResult result;
            if (doHighlight)
            {
                result = new LookupResult(text, Highlight(text, matchedTokens, prefixToken), score, payload);
            }
            else
            {
                result = new LookupResult(text, score, payload);
            }

            BoundedTreeAdd(results, result, actualNum);
        }

        return new List<Lookup.LookupResult>(results.Reverse());
    }

    /// <summary>
    /// Add an element to the tree respecting a size limit
    /// </summary>
    /// <param name="results">the tree to add in</param>
    /// <param name="result">the result we try to add</param>
    /// <param name="num">size limit</param>
    private static void BoundedTreeAdd(TreeSet<Lookup.LookupResult> results, Lookup.LookupResult result, int num)
    {
        int size = results.Count;
        if (size >= num && results.Min.Value >= result.Value)
        {
            return;
        }

        // Evict the weakest result only if the new one was actually inserted. The set rejects a
        // duplicate (same weight, key and payload), and evicting in that case would drop a distinct
        // suggestion without adding anything in its place.
        if (results.Add(result) && size >= num)
        {
            results.PollFirst();
        }
    }

    /// <summary>
    /// Create the coefficient to transform the weight.
    /// </summary>
    /// <param name="doc">id of the document</param>
    /// <param name="matchedTokens">tokens found in the query</param>
    /// <param name="prefixToken">unfinished token in the query</param>
    /// <returns>the coefficient</returns>
    /// <exception cref="IOException">If there are problems reading term vectors from the underlying Lucene
    ///     index.</exception>
    private double CreateCoefficient(TermVectors termVectors, int doc, HashSet<string> matchedTokens, string prefixToken)
    {
        Terms tv = termVectors.Get(doc, TextFieldName);
        TermsEnum it = tv.GetIterator();

        int position = int.MaxValue;
        BytesRef term;
        // find the closest token position
        while ((term = it.Next()) != null)
        {
            string docTerm = term.Utf8ToString();

            if (matchedTokens.Contains(docTerm) || (prefixToken != null && docTerm.StartsWith(prefixToken, StringComparison.Ordinal)))
            {
                PostingsEnum docPosEnum = it.GetPostings(null, PostingsEnum.Offsets);
                docPosEnum.NextDoc();

                // use the first occurrence of the term
                int p = docPosEnum.NextPosition();
                if (p < position)
                {
                    position = p;
                }
            }
        }

        // create corresponding coefficient based on position
        return CalculateCoefficient(position);
    }

    /// <summary>
    /// Calculate the weight coefficient based on the position of the first matching word. Subclass
    /// should override it to adapt it to particular needs
    /// </summary>
    /// <param name="position">of the first matching word in text</param>
    /// <returns>the coefficient</returns>
    protected virtual double CalculateCoefficient(int position)
    {
        double coefficient;
        switch (blenderType)
        {
            case BlenderType.PositionLinear:
                coefficient = 1 - LinearCoef * position;
                break;

            case BlenderType.PositionReciprocal:
                coefficient = 1.0 / (position + 1);
                break;

            case BlenderType.PositionExponentialReciprocal:
                coefficient = 1.0 / Math.Pow((position + 1.0), exponent);
                break;

            case BlenderType.Custom:
            default:
                coefficient = 1;
                break;
        }

        return coefficient;
    }

    private static readonly IComparer<Lookup.LookupResult> LookupComp = new LookUpComparator();

    private class LookUpComparator : IComparer<Lookup.LookupResult>
    {
        public virtual int Compare(Lookup.LookupResult o1, Lookup.LookupResult o2)
        {
            // order on weight
            if (o1.Value > o2.Value)
            {
                return 1;
            }
            else if (o1.Value < o2.Value)
            {
                return -1;
            }

            // otherwise on alphabetic order
            int keyCompare = CharsequenceComparator.Compare(o1.Key, o2.Key);

            if (keyCompare != 0)
            {
                return keyCompare;
            }

            // if same weight and title, use the payload if there is one
            if (o1.Payload != null)
            {
                return o1.Payload.CompareTo(o2.Payload);
            }

            return 0;
        }
    }
}
