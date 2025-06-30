using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queries.Function.Valuesource;
public class TFValueSource : TermFreqValueSource
{
    public TFValueSource(string field, string val, string indexedField, BytesRef indexedBytes) : base(field, val, indexedField, indexedBytes)
    {
    }

    public override string Name()
    {
        return "tf";
    }

    public override FunctionValues GetValues(Dictionary<object, object> context, LeafReaderContext readerContext)
    {
        Terms terms = Terms.GetTerms(readerContext.Reader(), indexedField);
        IndexSearcher searcher = (IndexSearcher)(context["searcher"]);
        TFIDFSimilarity similarity = IDFValueSource.AsTFIDF(searcher.GetSimilarity(), indexedField);
        if (similarity == null)
        {
            throw new NotSupportedException("requires a TFIDFSimilarity (such as ClassicSimilarity)");
        }

        return new AnonymousFloatDocValues(this, this, terms, similarity);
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
            return null;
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

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        internal PostingsEnum docs;
        internal int atDoc;
        internal int lastDocRequested = -1;
        AnonymousFloatDocValues()
        {
            Reset();
        }

        public void Reset()
        {
            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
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

        public override float FloatVal(int doc)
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
                    return similarity.Tf(0);
                }

                // a match!
                return similarity.Tf(docs.Freq());
            }
            catch (System.IO.IOException e)
            {
                throw new Exception("caught exception in function " + this.pclass.Description() + " : doc=" + doc, e);
            }
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly TFValueSource pclass;
        private readonly Terms terms;
        private readonly TFIDFSimilarity similarity;
        public AnonymousFloatDocValues(Lucene.Queries.Function.ValueSource vs, TFValueSource pclass, Terms terms, TFIDFSimilarity similarity) : base(vs)
        {
            this.pclass = pclass;
            this.terms = terms;
            this.similarity = similarity;
        }
    }
}