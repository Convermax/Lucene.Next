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
public class IntFieldSource : FieldCacheSource
{
    public IntFieldSource(string field) : base(field)
    {
    }

    public override string Description()
    {
        return "int(" + field + ')';
    }

    public override SortField GetSortField(bool reverse)
    {
        return new SortField(field, SortField.Type.INT, reverse);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        NumericDocValues arr = GetNumericDocValues(context, readerContext);
        return new AnonymousIntDocValues(this, arr);
    }

    private sealed class AnonymousIntDocValues : IntDocValues
    {
        internal int lastDocID;
        public override int IntVal(int doc)
        {
            if (Exists(doc))
            {
                return (int)(arr.LongValue());
            }
            else
            {
                return 0;
            }
        }

        public override string StrVal(int doc)
        {
            return Convert.ToString(IntVal(doc), CultureInfo.InvariantCulture);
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
        public AnonymousIntDocValues(Lucene.Queries.Function.ValueSource vs, NumericDocValues arr) : base(vs)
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
        if (o.GetType() != typeof(IntFieldSource))
            return false;
        IntFieldSource other = (IntFieldSource)(o);
        return base.Equals(other);
    }

    public override int GetHashCode()
    {
        int h = typeof(int).GetHashCode();
        h += base.GetHashCode();
        return h;
    }
}