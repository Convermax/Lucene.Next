using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Util;
using Lucene.Util.Mutable;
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
public class BytesRefFieldSource : FieldCacheSource
{
    public BytesRefFieldSource(string field) : base(field)
    {
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FieldInfo fieldInfo = readerContext.Reader().GetFieldInfos().FieldInfo(field);
        // To be sorted or not to be sorted, that is the question
        // TODO: do it cleaner?
        if (fieldInfo != null && fieldInfo.GetDocValuesType() == DocValuesType.BINARY)
        {
            BinaryDocValues arr = DocValues.GetBinary(readerContext.Reader(), field);
            return new AnonymousFunctionValues(this, arr);
        }
        else
        {
            return new AnonymousDocTermsIndexDocValues(this, readerContext, field, this);
        }
    }

    private sealed class AnonymousValueFiller : FunctionValues.ValueFiller
    {
        private readonly MutableValueStr mval = new MutableValueStr();
        private AnonymousFunctionValues aclass;

        public AnonymousValueFiller(AnonymousFunctionValues aclass)
        {
            this.aclass = aclass;
        }

        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.exists = this.aclass.Exists(doc);
            mval.value.Clear();
            this.aclass.BytesVal(doc, mval.value);
        }
    }

    private sealed class AnonymousFunctionValues : FunctionValues
    {
        internal int lastDocID = -1;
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

        public override bool BytesVal(int doc, BytesRefBuilder target)
        {
            BytesRef value;
            if (Exists(doc))
            {
                value = arr.BinaryValue();
            }
            else
            {
                value = null;
            }

            if (value == null || value.length == 0)
            {
                return false;
            }
            else
            {
                target.CopyBytes(value);
                return true;
            }
        }

        public override string StrVal(int doc)
        {
            BytesRefBuilder bytes = new BytesRefBuilder();
            return BytesVal(doc, bytes) ? bytes.Get().Utf8ToString() : null;
        }

        public override object ObjectVal(int doc)
        {
            return StrVal(doc);
        }

        public override string ToString(int doc)
        {
            return this.pclass.Description() + '=' + StrVal(doc);
        }

        public override ValueFiller GetValueFiller()
        {
            return new AnonymousValueFiller(this);
        }

        private readonly BytesRefFieldSource pclass;
        private readonly BinaryDocValues arr;
        public AnonymousFunctionValues(BytesRefFieldSource pclass, BinaryDocValues arr)
        {
            this.pclass = pclass;
            this.arr = arr;
        }
    }

    private sealed class AnonymousDocTermsIndexDocValues : DocTermsIndexDocValues
    {
        protected override string ToTerm(string readableValue)
        {
            return readableValue;
        }

        public override object ObjectVal(int doc)
        {
            return StrVal(doc);
        }

        public override string ToString(int doc)
        {
            return this.pclass.Description() + '=' + StrVal(doc);
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly string field;
        private readonly BytesRefFieldSource pclass;
        public AnonymousDocTermsIndexDocValues(Lucene.Queries.Function.ValueSource vs, Lucene.Index.LeafReaderContext readerContext, string field, BytesRefFieldSource pclass) : base(vs, readerContext, field)
        {
            this.readerContext = readerContext;
            this.field = field;
            this.pclass = pclass;
        }
    }
}