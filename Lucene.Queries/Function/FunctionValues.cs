using Lucene.Index;
using Lucene.Search;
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
using System.Globalization;

namespace Lucene.Queries.Function;
public abstract class FunctionValues
{
    public virtual byte ByteVal(int doc)
    {
        throw new NotSupportedException();
    }

    public virtual short ShortVal(int doc)
    {
        throw new NotSupportedException();
    }

    public virtual float FloatVal(int doc)
    {
        throw new NotSupportedException();
    }

    public virtual int IntVal(int doc)
    {
        throw new NotSupportedException();
    }

    public virtual long LongVal(int doc)
    {
        throw new NotSupportedException();
    }

    public virtual double DoubleVal(int doc)
    {
        throw new NotSupportedException();
    }

    // TODO: should we make a termVal, returns BytesRef?
    public virtual string StrVal(int doc)
    {
        throw new NotSupportedException();
    }

    public virtual bool BoolVal(int doc)
    {
        return IntVal(doc) != 0;
    }

    public virtual float[] FloatVectorVal(int doc)
    {
        throw new NotSupportedException();
    }

    public virtual short[] Float16VectorVal(int doc)
    {
        throw new NotSupportedException();
    }

    public virtual byte[] ByteVectorVal(int doc)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// returns the bytes representation of the string val - TODO: should this return the indexed raw
    /// bytes not?
    /// </summary>
    public virtual bool BytesVal(int doc, BytesRefBuilder target)
    {
        string s = StrVal(doc);
        if (s == null)
        {
            target.Clear();
            return false;
        }

        target.CopyChars(CharBuffer.Wrap(s));
        return true;
    }

    /// <summary>
    /// Native Java Object representation of the value
    /// </summary>
    public virtual object ObjectVal(int doc)
    {
        // most FunctionValues are functions, so by default return a Float()
        return FloatVal(doc);
    }

    /// <summary>
    /// Returns true if there is a value for this document
    /// </summary>
    public virtual bool Exists(int doc)
    {
        return true;
    }

    /// <summary>
    /// </summary>
    /// <param name = "doc">The doc to retrieve to sort ordinal for</param>
    /// <returns>the sort ordinal for the specified doc TODO: Maybe we can just use intVal for this...</returns>
    public virtual int OrdVal(int doc)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// </summary>
    /// <returns>the number of unique sort ordinals this instance has</returns>
    public virtual int NumOrd()
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// An estimate of the expected cost to return a value for a document. It's intended to be used by
    /// TwoPhaseIterator.matchCost implementations. Returns an expected cost in number of simple
    /// operations like addition, multiplication, comparing two numbers and indexing an array. The
    /// returned value must be positive.
    /// </summary>
    public virtual float Cost()
    {
        return 100;
    }

    public abstract string ToString(int doc);
    /// <summary>
    /// Abstraction of the logic required to fill the value of a specified doc into a reusable {@link
    /// MutableValue}. Implementations of {@link FunctionValues} are encouraged to define their own
    /// implementations of ValueFiller if their value is not a float.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public abstract class ValueFiller
    {
        /// <summary>
        /// MutableValue will be reused across calls
        /// </summary>
        public abstract MutableValue GetValue();
        /// <summary>
        /// MutableValue will be reused across calls. Returns true if the value exists.
        /// </summary>
        public abstract void FillValue(int doc);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual ValueFiller GetValueFiller()
    {
        return new AnonymousValueFiller(this);
    }

    private sealed class AnonymousValueFiller : ValueFiller
    {
        private readonly MutableValueFloat mval = new MutableValueFloat();
        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.value = this.pclass.FloatVal(doc);
        }

        private readonly FunctionValues pclass;
        public AnonymousValueFiller(FunctionValues pclass)
        {
            this.pclass = pclass;
        }
    }

    // For Functions that can work with multiple values from the same document.  This does not apply
    // to all functions
    public virtual void ByteVal(int doc, byte[] vals)
    {
        throw new NotSupportedException();
    }

    public virtual void ShortVal(int doc, short[] vals)
    {
        throw new NotSupportedException();
    }

    public virtual void FloatVal(int doc, float[] vals)
    {
        throw new NotSupportedException();
    }

    public virtual void IntVal(int doc, int[] vals)
    {
        throw new NotSupportedException();
    }

    public virtual void LongVal(int doc, long[] vals)
    {
        throw new NotSupportedException();
    }

    public virtual void DoubleVal(int doc, double[] vals)
    {
        throw new NotSupportedException();
    }

    // TODO: should we make a termVal, fills BytesRef[]?
    public virtual void StrVal(int doc, string[] vals)
    {
        throw new NotSupportedException();
    }

    public virtual Explanation Explain(int doc)
    {
        return Explanation.Match(FloatVal(doc), ToString(doc));
    }

    /// <summary>
    /// Yields a {@link Scorer} that matches all documents, and that which produces scores equal to
    /// {@link #floatVal(int)}.
    /// </summary>
    public virtual ValueSourceScorer GetScorer(LeafReaderContext readerContext)
    {
        return new AnonymousValueSourceScorer(readerContext, this);
    }

    private sealed class AnonymousValueSourceScorer : ValueSourceScorer
    {
        public AnonymousValueSourceScorer(LeafReaderContext readerContext, FunctionValues values) : base(readerContext, values)
        {
        }

        public override bool Matches(int doc)
        {
            return true;
        }

        protected override float MatchCost()
        {
            return 0F;
        }
    }

    /// <summary>
    /// Yields a {@link Scorer} that matches documents with values between the specified range, and
    /// that which produces scores equal to {@link #floatVal(int)}.
    /// </summary>
     // A RangeValueSource can't easily be a ValueSource that takes another ValueSource
    // because it needs different behavior depending on the type of fields.  There is also
    // a setup cost - parsing and normalizing params, and doing a binary search on the StringIndex.
    // TODO: change "reader" to LeafReaderContext
    public virtual ValueSourceScorer GetRangeScorer(LeafReaderContext readerContext, string lowerVal, string upperVal, bool includeLower, bool includeUpper)
    {
        float lower;
        float upper;
        if (lowerVal == null)
        {
            lower = float.NegativeInfinity;
        }
        else
        {
            lower = float.Parse(lowerVal, System.Globalization.CultureInfo.InvariantCulture);
        }

        if (upperVal == null)
        {
            upper = float.PositiveInfinity;
        }
        else
        {
            upper = float.Parse(upperVal, System.Globalization.CultureInfo.InvariantCulture);
        }

        float l = lower;
        float u = upper;
        if (includeLower && includeUpper)
        {
            return new AnonymousValueSourceScorer1(readerContext, this, this, l, u);
        }
        else if (includeLower && !includeUpper)
        {
            return new AnonymousValueSourceScorer2(readerContext, this, this, l, u);
        }
        else if (!includeLower && includeUpper)
        {
            return new AnonymousValueSourceScorer3(readerContext, this, this, l, u);
        }
        else
        {
            return new AnonymousValueSourceScorer4(readerContext, this, this, l, u);
        }
    }

    private sealed class AnonymousValueSourceScorer1 : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            float docVal = this.pclass.FloatVal(doc);
            return docVal >= l && docVal <= u;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly FunctionValues pclass;
        private readonly float l;
        private readonly float u;
        public AnonymousValueSourceScorer1(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, FunctionValues pclass, float l, float u) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.l = l;
            this.u = u;
        }
    }

    private sealed class AnonymousValueSourceScorer2 : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            float docVal = this.pclass.FloatVal(doc);
            return docVal >= l && docVal < u;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly FunctionValues pclass;
        private readonly float l;
        private readonly float u;
        public AnonymousValueSourceScorer2(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, FunctionValues pclass, float l, float u) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.l = l;
            this.u = u;
        }
    }

    private sealed class AnonymousValueSourceScorer3 : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            float docVal = this.pclass.FloatVal(doc);
            return docVal > l && docVal <= u;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly FunctionValues pclass;
        private readonly float l;
        private readonly float u;
        public AnonymousValueSourceScorer3(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, FunctionValues pclass, float l, float u) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.l = l;
            this.u = u;
        }
    }

    private sealed class AnonymousValueSourceScorer4 : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            float docVal = this.pclass.FloatVal(doc);
            return docVal > l && docVal < u;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly FunctionValues pclass;
        private readonly float l;
        private readonly float u;
        public AnonymousValueSourceScorer4(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, FunctionValues pclass, float l, float u) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.l = l;
            this.u = u;
        }
    }
}