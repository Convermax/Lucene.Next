using Lucene.Index;
using Lucene.Queries.Function;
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

namespace Lucene.Queries.Function.Docvalues;
public abstract class DocTermsIndexDocValues : FunctionValues
{
    protected readonly SortedDocValues termsIndex;
    protected readonly ValueSource vs;
    protected readonly MutableValueStr val = new MutableValueStr();
    protected readonly CharsRefBuilder spareChars = new CharsRefBuilder();
    private int lastDocID;
    public DocTermsIndexDocValues(ValueSource vs, LeafReaderContext context, string field) : this(vs, Open(context, field))
    {
    }

    protected DocTermsIndexDocValues(ValueSource vs, SortedDocValues termsIndex)
    {
        this.vs = vs;
        this.termsIndex = termsIndex;
    }

    protected virtual int GetOrdForDoc(int doc)
    {
        if (doc < lastDocID)
        {
            throw new ArgumentException("docs were sent out-of-order: lastDocID=" + lastDocID + " vs docID=" + doc);
        }

        lastDocID = doc;
        int curDocID = termsIndex.DocID();
        if (doc > curDocID)
        {
            curDocID = termsIndex.Advance(doc);
        }

        if (doc == curDocID)
        {
            return termsIndex.OrdValue();
        }
        else
        {
            return -1;
        }
    }

    protected abstract string ToTerm(string readableValue);
    public override bool Exists(int doc)
    {
        return GetOrdForDoc(doc) >= 0;
    }

    public override int OrdVal(int doc)
    {
        return GetOrdForDoc(doc);
    }

    public override int NumOrd()
    {
        return termsIndex.GetValueCount();
    }

    public override bool BytesVal(int doc, BytesRefBuilder target)
    {
        target.Clear();
        if (GetOrdForDoc(doc) == -1)
        {
            return false;
        }
        else
        {
            target.CopyBytes(termsIndex.LookupOrd(termsIndex.OrdValue()));
            return true;
        }
    }

    public override string StrVal(int doc)
    {
        if (GetOrdForDoc(doc) == -1)
        {
            return null;
        }

        BytesRef term = termsIndex.LookupOrd(termsIndex.OrdValue());
        spareChars.CopyUTF8Bytes(term);
        return spareChars.ToString();
    }

    public override bool BoolVal(int doc)
    {
        return Exists(doc);
    }

    public abstract override object ObjectVal(int doc); // force subclasses to override
    public override ValueSourceScorer GetRangeScorer(LeafReaderContext readerContext, string lowerVal, string upperVal, bool includeLower, bool includeUpper)
    {
        // TODO: are lowerVal and upperVal in indexed form or not?
        lowerVal = lowerVal == null ? null : ToTerm(lowerVal);
        upperVal = upperVal == null ? null : ToTerm(upperVal);
        int lower = int.MinValue;
        if (lowerVal != null)
        {
            lower = termsIndex.LookupTerm(new BytesRef(lowerVal));
            if (lower < 0)
            {
                lower = -lower - 1;
            }
            else if (!includeLower)
            {
                lower++;
            }
        }

        int upper = int.MaxValue;
        if (upperVal != null)
        {
            upper = termsIndex.LookupTerm(new BytesRef(upperVal));
            if (upper < 0)
            {
                upper = -upper - 2;
            }
            else if (!includeUpper)
            {
                upper--;
            }
        }

        int ll = lower;
        int uu = upper;
        return new AnonymousValueSourceScorer(readerContext, this, this, ll, uu);
    }

    private sealed class AnonymousValueSourceScorer : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            float docVal = this.pclass.OrdVal(doc);
            return docVal >= ll && docVal <= uu;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly DocTermsIndexDocValues pclass;
        private readonly int ll;
        private readonly int uu;
        public AnonymousValueSourceScorer(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, DocTermsIndexDocValues pclass, int ll, int uu) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.ll = ll;
            this.uu = uu;
        }
    }

    public override string ToString(int doc)
    {
        return vs.Description() + '=' + StrVal(doc);
    }

    public override ValueFiller GetValueFiller()
    {
        return new AnonymousValueFiller(this);
    }

    private sealed class AnonymousValueFiller : ValueFiller
    {
        private readonly MutableValueStr mval = new MutableValueStr();
        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            int ord = this.pclass.GetOrdForDoc(doc);
            mval.value.Clear();
            mval.exists = ord >= 0;
            if (mval.exists)
            {
                mval.value.CopyBytes(this.pclass.termsIndex.LookupOrd(ord));
            }
        }

        private readonly DocTermsIndexDocValues pclass;
        public AnonymousValueFiller(DocTermsIndexDocValues pclass)
        {
            this.pclass = pclass;
        }
    }

    // TODO: why?
    internal static SortedDocValues Open(LeafReaderContext context, string field)
    {
        try
        {
            return DocValues.GetSorted(context.Reader(), field);
        }
        catch (Exception e)
        {
            throw new DocTermsIndexException(field, e);
        }
    }

    /// <summary>
    /// Custom Exception to be thrown when the DocTermsIndex for a field cannot be generated
    /// </summary>
    public sealed class DocTermsIndexException : Exception
    {
        public DocTermsIndexException(string fieldName, Exception cause) : base("Can't initialize DocTermsIndex to generate (function) FunctionValues for field: " + fieldName, cause)
        {
        }
    }
}