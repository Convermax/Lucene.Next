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
using System.Globalization;

namespace Lucene.Queries.Function.Valuesource;
public class LongFieldSource : FieldCacheSource
{
    public LongFieldSource(string field) : base(field)
    {
    }

    public override string Description()
    {
        return "long(" + field + ')';
    }

    public virtual long ExternalToLong(string extVal)
    {
        return long.Parse(extVal, CultureInfo.InvariantCulture);
    }

    public virtual object LongToObject(long val)
    {
        return val;
    }

    public virtual string LongToString(long val)
    {
        return LongToObject(val).ToString();
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortField(field, SortField.Type.LONG, reverse);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        NumericDocValues arr = GetNumericDocValues(context, readerContext);
        return new AnonymousLongDocValues(this, this, arr);
    }

    private sealed class AnonymousLongDocValues : LongDocValues
    {
        internal int lastDocID;
        public override long LongVal(int doc)
        {
            if (Exists(doc))
            {
                return arr.LongValue();
            }
            else
            {
                return 0;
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

        public override object ObjectVal(int doc)
        {
            if (Exists(doc))
            {
                long value = LongVal(doc);
                return this.pclass.LongToObject(value);
            }
            else
            {
                return null;
            }
        }

        public override string StrVal(int doc)
        {
            if (Exists(doc))
            {
                long value = LongVal(doc);
                return this.pclass.LongToString(value);
            }
            else
            {
                return null;
            }
        }

        protected override long ExternalToLong(string extVal)
        {
            return this.pclass.ExternalToLong(extVal);
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly LongFieldSource pclass;
        private readonly NumericDocValues arr;
        public AnonymousLongDocValues(Lucene.Queries.Function.ValueSource vs, LongFieldSource pclass, NumericDocValues arr) : base(vs)
        {
            this.pclass = pclass;
            this.arr = arr;
        }
    }

    protected virtual NumericDocValues GetNumericDocValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return DocValues.GetNumeric(readerContext.Reader(), field);
    }

    public override bool Equals(object o)
    {
        if (o.GetType() != this.GetType())
            return false;
        LongFieldSource other = (LongFieldSource)(o);
        return base.Equals(other);
    }

    public override int GetHashCode()
    {
        int h = GetType().GetHashCode();
        h += base.GetHashCode();
        return h;
    }
}