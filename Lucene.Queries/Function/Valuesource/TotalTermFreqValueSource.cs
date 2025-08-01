using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Search;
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
public class TotalTermFreqValueSource : ValueSource
{
    protected readonly string field;
    protected readonly string indexedField;
    protected readonly string val;
    protected readonly BytesRef indexedBytes;
    public TotalTermFreqValueSource(string field, string val, string indexedField, BytesRef indexedBytes)
    {
        this.field = field;
        this.val = val;
        this.indexedField = indexedField;
        this.indexedBytes = indexedBytes;
    }

    public virtual string Name()
    {
        return "totaltermfreq";
    }

    public override string Description()
    {
        return Name() + '(' + field + ',' + val + ')';
    }

    public override FunctionValues GetValues(Dictionary<object, object> context, LeafReaderContext readerContext)
    {
        return (FunctionValues)(context[this ]);
    }

    public override void CreateWeight(Dictionary<object, object> context, IndexSearcher searcher)
    {
        long totalTermFreq = 0;
        foreach (LeafReaderContext readerContext in searcher.GetTopReaderContext().Leaves())
        {
            long val = readerContext.Reader().TotalTermFreq(new Term(indexedField, indexedBytes));
            if (!(val != -1))
                Debug.Fail("val!=-1");
            totalTermFreq += val;
        }

        long ttf = totalTermFreq;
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
        return GetType().GetHashCode() + indexedField.GetHashCode() * 29 + indexedBytes.GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        TotalTermFreqValueSource other = (TotalTermFreqValueSource)(o);
        return this.indexedField.Equals(other.indexedField) && this.indexedBytes.Equals(other.indexedBytes);
    }
}