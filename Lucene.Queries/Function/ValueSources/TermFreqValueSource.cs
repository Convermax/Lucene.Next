using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <para>
/// Function that returns <c>Lucene.Index.PostingsEnum.Freq()</c> for the supplied term
/// in every document.
/// </para>
/// <para>
/// If the term does not exist in the document, returns 0. If frequencies are omitted, returns 1.
/// </para>
/// </summary>
public class TermFreqValueSource : DocFreqValueSource
{
    public TermFreqValueSource(string field, string val, string indexedField, BytesRef indexedBytes) : base(field, val, indexedField, indexedBytes)
    {
    }

    public override string Name()
    {
        return "termfreq";
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        Terms terms = Terms.GetTerms(readerContext.Reader(), indexedField);
        return new AnonymousIntDocValues(this, this, terms);
    }

    private sealed class AnonymousPostingsEnum : PostingsEnum
    {
        public override int Freq()
        {
            return 0;
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            throw new NotSupportedException();
        }

        public override int DocID()
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        public override int NextDoc()
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        public override int Advance(int target)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        public override long Cost()
        {
            return 0;
        }
    }

    private sealed class AnonymousIntDocValues : IntDocValues
    {
        internal PostingsEnum docs;
        internal int atDoc;
        internal int lastDocRequested = -1;
        public AnonymousIntDocValues(ValueSource vs, TermFreqValueSource pclass, Terms terms) : base(vs)
        {
            this.pclass = pclass;
            this.terms = terms;
            Reset();
        }

        public void Reset()
        {
            TermsEnum termsEnum = terms.GetEnumerator();
            if (termsEnum.SeekExact(this.pclass.indexedBytes))
            {
                docs = termsEnum.Postings(null);
            }
            else
            {
                docs = null;
            }

            if (docs == null)
            {
                docs = new AnonymousPostingsEnum();
            }

            atDoc = -1;
        }

        public override int IntVal(int doc)
        {
            try
            {
                if (doc < lastDocRequested)
                {
                    // out-of-order access.... reset
                    Reset();
                }

                lastDocRequested = doc;
                if (atDoc < doc)
                {
                    atDoc = docs.Advance(doc);
                }

                if (atDoc > doc)
                {
                    // term doesn't match this document... either because we hit the
                    // end, or because the next doc is after this doc.
                    return 0;
                }

                // a match!
                return docs.Freq();
            }
            catch (IOException e)
            {
                throw new Exception("caught exception in function " + this.pclass.Description() + " : doc=" + doc, e);
            }
        }

        private readonly TermFreqValueSource pclass;
        private readonly Terms terms;
    }
}
