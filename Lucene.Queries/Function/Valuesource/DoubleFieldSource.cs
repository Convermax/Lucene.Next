using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Search;
using static Lucene.Search.SortField;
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
public class DoubleFieldSource : FieldCacheSource
{
    public DoubleFieldSource(string field) : base(field)
    {
    }

    public override string Description()
    {
        return "double(" + field + ')';
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortField(field, SortField.Type.DOUBLE, reverse);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        NumericDocValues arr = GetNumericDocValues(context, readerContext);
        return new AnonymousDoubleDocValues(this, arr);
    }

    private sealed class AnonymousDoubleDocValues : DoubleDocValues
    {
        internal int lastDocID;
        public override double DoubleVal(int doc)
        {
            if (Exists(doc))
            {
                return BitConverter.Int64BitsToDouble(arr.LongValue());
            }
            else
            {
                return 0.0;
            }
        }

        public override bool Exists(int doc)
        {
            if (doc < lastDocID)
            {
                throw new ArgumentException("docs were sent out-of-order: lastDocID=" + lastDocID + " vs docID=" + doc);
            }

            lastDocID = doc;
            int curDocID = arr.DocID();
            if (doc > curDocID)
            {
                curDocID = arr.Advance(doc);
            }

            return doc == curDocID;
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly NumericDocValues arr;
        public AnonymousDoubleDocValues(Lucene.Queries.Function.ValueSource vs, NumericDocValues arr) : base(vs)
        {
            this.arr = arr;
        }
    }

    protected virtual NumericDocValues GetNumericDocValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return DocValues.GetNumeric(readerContext.Reader(), field);
    }

    public override bool Equals(object o)
    {
        if (o.GetType() != typeof(DoubleFieldSource))
            return false;
        DoubleFieldSource other = (DoubleFieldSource)(o);
        return base.Equals(other);
    }

    public override int GetHashCode()
    {
        int h = typeof(double).GetHashCode();
        h += base.GetHashCode();
        return h;
    }
}