using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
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
        SortedDocValues terms = DocValues.GetSorted(readerContext.Reader(), field);
        IndexReader top = ReaderUtil.GetTopLevelContext(readerContext).Reader();
        Terms t = MultiTerms.GetTerms(top, qfield);
        Lucene.Index.TermsEnum termsEnum = t == null ? TermsEnum.EMPTY : t.GetEnumerator();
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

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly SortedDocValues terms;
        private readonly Lucene.Index.TermsEnum termsEnum;
        public AnonymousIntDocValues(Lucene.Queries.Function.ValueSource vs, SortedDocValues terms, Lucene.Index.TermsEnum termsEnum) : base(vs)
        {
            this.terms = terms;
            this.termsEnum = termsEnum;
        }
    }

    public override bool Equals(object o)
    {
        if (o.GetType() != typeof(JoinDocFreqValueSource))
            return false;
        JoinDocFreqValueSource other = (JoinDocFreqValueSource)(o);
        if (!qfield.Equals(other.qfield))
            return false;
        return base.Equals(other);
    }

    public override int GetHashCode()
    {
        return qfield.GetHashCode() + base.GetHashCode();
    }
}