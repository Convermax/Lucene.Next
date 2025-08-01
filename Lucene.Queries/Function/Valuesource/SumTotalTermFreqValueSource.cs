using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Search;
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
public class SumTotalTermFreqValueSource : ValueSource
{
    protected readonly string indexedField;
    public SumTotalTermFreqValueSource(string indexedField)
    {
        this.indexedField = indexedField;
    }

    public virtual string Name()
    {
        return "sumtotaltermfreq";
    }

    public override string Description()
    {
        return Name() + '(' + indexedField + ')';
    }

    public override FunctionValues GetValues(Dictionary<object, object> context, LeafReaderContext readerContext)
    {
        return (FunctionValues)(context[this ]);
    }

    public override void CreateWeight(Dictionary<object, object> context, IndexSearcher searcher)
    {
        long sumTotalTermFreq = 0;
        foreach (LeafReaderContext readerContext in searcher.GetTopReaderContext().Leaves())
        {
            Terms terms = Terms.GetTerms(readerContext.Reader(), indexedField);
            long v = terms.GetSumTotalTermFreq();
            if (!(v != -1))
                Debug.Fail("v!=-1");
            sumTotalTermFreq += v;
        }

        long ttf = sumTotalTermFreq;
        context.Put(this, new AnonymousLongDocValues(this));
    }

    private sealed class AnonymousLongDocValues : LongDocValues
    {
        public AnonymousLongDocValues(ValueSource vs) : base(vs)
        {
        }

        public override long LongVal(int doc)
        {
            return ttf;
        }
    }

    public override int GetHashCode()
    {
        return GetType().GetHashCode() + indexedField.GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        SumTotalTermFreqValueSource other = (SumTotalTermFreqValueSource)(o);
        return this.indexedField.Equals(other.indexedField);
    }
}