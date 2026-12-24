using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Util;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Use a field value and find the Document Frequency within another field.
/// </summary>
/// <remarks>Since: solr 4.0</remarks>
public class JoinDocFreqValueSource : FieldCacheSource
{
    public static readonly string NAME = "joindf";
    protected readonly string qfield;
    public JoinDocFreqValueSource(string field, string qfield) : base(field)
    {
        this.qfield = qfield;
    }

    public override string Description()
    {
        return NAME + "(" + field + ":(" + qfield + "))";
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        SortedDocValues terms = Index.DocValues.GetSorted(readerContext.Reader(), field);
        IndexReader top = ReaderUtil.GetTopLevelContext(readerContext).Reader();
        Terms t = MultiTerms.GetTerms(top, qfield);
        TermsEnum termsEnum = t == null ? TermsEnum.EMPTY : t.GetEnumerator();
        return new AnonymousIntDocValues(this, terms, termsEnum);
    }

    private sealed class AnonymousIntDocValues : IntDocValues
    {
        internal int lastDocID = -1;
        public override int IntVal(int doc)
        {
            if (doc < lastDocID)
            {
                throw new ArgumentException("docs were sent out-of-order: lastDocID=" + lastDocID + " vs docID=" + doc);
            }

            lastDocID = doc;
            int curDocID = terms.DocID();
            if (doc > curDocID)
            {
                curDocID = terms.Advance(doc);
            }

            if (doc == curDocID)
            {
                BytesRef term = terms.LookupOrd(terms.OrdValue());
                if (termsEnum.SeekExact(term))
                {
                    return termsEnum.DocFreq();
                }
            }

            return 0;
        }

        private readonly SortedDocValues terms;
        private readonly TermsEnum termsEnum;
        public AnonymousIntDocValues(ValueSource vs, SortedDocValues terms, TermsEnum termsEnum) : base(vs)
        {
            this.terms = terms;
            this.termsEnum = termsEnum;
        }
    }

    public override bool Equals(object o)
    {
        if (o.GetType() != typeof(JoinDocFreqValueSource))
            return false;
        JoinDocFreqValueSource other = (JoinDocFreqValueSource)o;
        if (!qfield.Equals(other.qfield))
            return false;
        return base.Equals(other);
    }

    public override int GetHashCode()
    {
        return qfield.GetHashCode() + base.GetHashCode();
    }
}
