using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Search;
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
public class QueryValueSource : ValueSource
{
    internal readonly Query q;
    internal readonly float defVal;
    public QueryValueSource(Query q, float defVal) : base()
    {
        if (q == null)
        {
            throw new ArgumentException("query cannot be null");
        }

        this.q = q;
        this.defVal = defVal;
    }

    public virtual Query GetQuery()
    {
        return q;
    }

    public virtual float GetDefaultValue()
    {
        return defVal;
    }

    public override string Description()
    {
        return "query(" + q + ",def=" + JavaText.Format(defVal) + ")";
    }

    public override FunctionValues GetValues(IDictionary<object, object> fcontext, LeafReaderContext readerContext)
    {
        return new QueryDocValues(this, readerContext, fcontext);
    }

    public override int GetHashCode()
    {
        return q.GetHashCode() * 29;
    }

    public override bool Equals(object o)
    {
        if (typeof(QueryValueSource) != o.GetType())
            return false;
        QueryValueSource other = (QueryValueSource)(o);
        return this.q.Equals(other.q) && this.defVal == other.defVal;
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        Query rewritten = searcher.Rewrite(q);
        Weight w = searcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
        context.Put(this, w);
    }
}

internal class QueryDocValues : FloatDocValues
{
    internal readonly LeafReaderContext readerContext;
    internal readonly Weight weight;
    internal readonly float defVal;
    internal readonly IDictionary<object, object> fcontext;
    internal readonly Query q;
    internal Scorer scorer;
    internal DocIdSetIterator disi;
    internal TwoPhaseIterator tpi;
    internal bool? thisDocMatches;
    // the last document requested
    internal int lastDocRequested = -1;
    public QueryDocValues(QueryValueSource vs, LeafReaderContext readerContext, IDictionary<object, object> fcontext) : base(vs)
    {
        this.readerContext = readerContext;
        this.defVal = vs.defVal;
        this.q = vs.q;
        this.fcontext = fcontext;
        Weight? w = fcontext == null ? null : (Weight?)(fcontext.GetValueOrDefaultNullable(vs));
        if (w == null)
        {
            IndexSearcher weightSearcher;
            if (fcontext == null)
            {
                weightSearcher = new IndexSearcher(ReaderUtil.GetTopLevelContext(readerContext));
            }
            else
            {
                weightSearcher = (IndexSearcher)(fcontext.GetOrDefault("searcher", null));
                if (weightSearcher == null)
                {
                    weightSearcher = new IndexSearcher(ReaderUtil.GetTopLevelContext(readerContext));
                }
            }

            vs.CreateWeight(fcontext, weightSearcher);
            w = (Weight)(fcontext[vs]);
        }

        weight = w;
    }

    public override float FloatVal(int doc)
    {
        try
        {
            return Exists(doc) ? scorer.Score() : defVal;
        }
        catch (System.IO.IOException e)
        {
            throw new Exception("caught exception in QueryDocVals(" + q + ") doc=" + doc, e);
        }
    }

    public override bool Exists(int doc)
    {
        if (doc < lastDocRequested)
        {
            throw new ArgumentException("docs were sent out-of-order: lastDocID=" + lastDocRequested + " vs docID=" + doc);
        }

        lastDocRequested = doc;
        try
        {
            if (disi == null)
            {
                scorer = weight.Scorer(readerContext);
                if (scorer == null)
                {
                    disi = DocIdSetIterator.Empty();
                }
                else
                {
                    tpi = scorer.TwoPhaseIterator();
                    disi = tpi == null ? scorer.GetEnumerator() : tpi.Approximation();
                }

                thisDocMatches = null;
            }

            if (disi.DocID() < doc)
            {
                disi.Advance(doc);
                thisDocMatches = null;
            }

            if (disi.DocID() == doc)
            {
                if (thisDocMatches == null)
                {
                    thisDocMatches = tpi == null || tpi.Matches();
                }

                return thisDocMatches.Value;
            }
            else
            {
                return false;
            }
        }
        catch (System.IO.IOException e)
        {
            throw new Exception("caught exception in QueryDocVals(" + q + ") doc=" + doc, e);
        }
    }

    public override object ObjectVal(int doc)
    {
        return FloatVal(doc);
    }

    public override ValueFiller GetValueFiller()
    {
        //
        // TODO: if we want to support more than one value-filler or a value-filler in conjunction with
        // the FunctionValues, then members like "scorer" should be per ValueFiller instance.
        // Or we can say that the user should just instantiate multiple FunctionValues.
        //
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
            try
            {
                if (this.pclass.Exists(doc))
                {
                    mval.value = this.pclass.scorer.Score();
                    mval.exists = true;
                }
                else
                {
                    mval.value = this.pclass.defVal;
                    mval.exists = false;
                }
            }
            catch (System.IO.IOException e)
            {
                throw new Exception("caught exception in QueryDocVals(" + this.pclass.q + ") doc=" + doc, e);
            }
        }

        private readonly QueryDocValues pclass;
        public AnonymousValueFiller(QueryDocValues pclass)
        {
            this.pclass = pclass;
        }
    }

    public override string ToString(int doc)
    {
        return "query(" + q + ",def=" + JavaText.Format(defVal) + ")=" + JavaText.Format(FloatVal(doc));
    }
}