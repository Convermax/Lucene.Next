using Lucene.Index;
using Lucene.Search.Suggest;
using Lucene.Util;

namespace Lucene.Search.Spell;

/// <summary>
/// <para>
/// HighFrequencyDictionary: terms taken from the given field of a Lucene index, which appear in a
/// number of documents above a given threshold.
/// </para>
/// <para>
/// Threshold is a value in [0..1] representing the minimum number of documents (of the total)
/// where a term should appear.
/// </para>
/// <para>
/// Based on LuceneDictionary.
/// </para>
/// </summary>
public class HighFrequencyDictionary : IDictionary
{
    private IndexReader reader;
    private string field;
    private float thresh;

    /// <summary>
    /// <para>
    /// Creates a new IDictionary, pulling source terms from the specified <c>field</c> in the
    /// provided <c>reader</c>.
    /// </para>
    /// <para>
    /// Terms appearing in less than <c>thresh</c> percentage of documents will be excluded.
    /// </para>
    /// </summary>
    public HighFrequencyDictionary(IndexReader reader, string field, float thresh)
    {
        this.reader = reader;
        this.field = field;
        this.thresh = thresh;
    }

    public IInputIterator GetEntryIterator() => new HighFrequencyIterator(this);

    internal sealed class HighFrequencyIterator : IInputIterator
    {
        private readonly HighFrequencyDictionary pclass;
        private readonly BytesRefBuilder spare = new BytesRefBuilder();
        private readonly TermsEnum termsEnum;
        private int minNumDocs;
        private long freq;

        internal HighFrequencyIterator(HighFrequencyDictionary pclass)
        {
            this.pclass = pclass;
            Terms terms = MultiTerms.GetTerms(pclass.reader, pclass.field);
            if (terms != null)
            {
                termsEnum = terms.GetIterator();
            }
            else
            {
                termsEnum = null;
            }

            minNumDocs = (int)(pclass.thresh * (float)pclass.reader.NumDocs);
        }

        private bool IsFrequent(int freq)
        {
            return freq >= minNumDocs;
        }

        public long Weight()
        {
            return freq;
        }

        public BytesRef Next()
        {
            if (termsEnum != null)
            {
                BytesRef next;
                while ((next = termsEnum.Next()) != null)
                {
                    if (IsFrequent(termsEnum.DocFreq))
                    {
                        freq = termsEnum.DocFreq;
                        spare.CopyBytes(next);
                        return spare.Get();
                    }
                }
            }

            return null;
        }

        public BytesRef Payload()
        {
            return null;
        }

        public bool HasPayloads()
        {
            return false;
        }

        public HashSet<BytesRef> Contexts()
        {
            return null;
        }

        public bool HasContexts()
        {
            return false;
        }
    }
}
