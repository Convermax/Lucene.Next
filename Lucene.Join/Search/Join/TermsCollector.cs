using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// A collector that collects all terms from a specified field matching the query.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal abstract class TermsCollector<Dv> : DocValuesTermsCollector<Dv>
{
    internal TermsCollector(Func<LeafReader, Dv> docValuesCall) : base(docValuesCall)
    {
    }

    internal readonly BytesRefHash collectorTerms = new BytesRefHash();

    public virtual BytesRefHash CollectorTerms => collectorTerms;

    /// <summary>
    /// Chooses the right <see cref="TermsCollector{Dv}"/> implementation.
    /// </summary>
    /// <param name="field">The field to collect terms for</param>
    /// <param name="multipleValuesPerDocument">Whether the field to collect terms for has multiple values per
    ///     document.</param>
    /// <returns>a <see cref="TermsCollector{Dv}"/> instance</returns>
    internal static ICollector Create(string field, bool multipleValuesPerDocument)
    {
        return multipleValuesPerDocument ? new MV(DocValuesTermsCollector<SortedSetDocValues>.SortedSetDocValues(field)) : new SV(DocValuesTermsCollector<SortedDocValues>.SortedDocValues(field));
    }

    // impl that works with multiple values per document
    internal class MV : TermsCollector<SortedSetDocValues>
    {
        internal MV(Func<LeafReader, SortedSetDocValues> docValuesCall) : base(docValuesCall)
        {
        }

        public override void Collect(int doc)
        {
            if (doc > docValues.DocID)
            {
                docValues.Advance(doc);
            }

            if (doc == docValues.DocID)
            {
                for (int i = 0; i < docValues.DocValueCount; i++)
                {
                    BytesRef term = docValues.LookupOrd(docValues.NextOrd());
                    collectorTerms.Add(term);
                }
            }
        }
    }

    // impl that works with single value per document
    internal class SV : TermsCollector<SortedDocValues>
    {
        internal SV(Func<LeafReader, SortedDocValues> docValuesCall) : base(docValuesCall)
        {
        }

        public override void Collect(int doc)
        {
            BytesRef term;
            if (docValues.AdvanceExact(doc))
            {
                term = docValues.LookupOrd(docValues.OrdValue);
            }
            else
            {
                term = new BytesRef(BytesRef.EmptyBytes);
            }

            collectorTerms.Add(term);
        }
    }

    public override Lucene.Search.ScoreMode ScoreMode => Lucene.Search.ScoreMode.CompleteNoScores;
}
