using Lucene.Index;
using Lucene.Queries.Function;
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
public class IfFunction : BoolFunction
{
    private readonly ValueSource ifSource;
    private readonly ValueSource trueSource;
    private readonly ValueSource falseSource;
    public IfFunction(ValueSource ifSource, ValueSource trueSource, ValueSource falseSource)
    {
        this.ifSource = ifSource;
        this.trueSource = trueSource;
        this.falseSource = falseSource;
    }

    public override FunctionValues GetValues(Dictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues ifVals = ifSource.GetValues(context, readerContext);
        FunctionValues trueVals = trueSource.GetValues(context, readerContext);
        FunctionValues falseVals = falseSource.GetValues(context, readerContext);
        return new AnonymousFunctionValues(ifVals, trueVals, falseVals);
    }

    private sealed class AnonymousFunctionValues : FunctionValues
    {
        public override byte ByteVal(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.ByteVal(doc) : falseVals.ByteVal(doc);
        }

        public override short ShortVal(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.ShortVal(doc) : falseVals.ShortVal(doc);
        }

        public override float FloatVal(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.FloatVal(doc) : falseVals.FloatVal(doc);
        }

        public override int IntVal(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.IntVal(doc) : falseVals.IntVal(doc);
        }

        public override long LongVal(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.LongVal(doc) : falseVals.LongVal(doc);
        }

        public override double DoubleVal(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.DoubleVal(doc) : falseVals.DoubleVal(doc);
        }

        public override string StrVal(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.StrVal(doc) : falseVals.StrVal(doc);
        }

        public override bool BoolVal(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.BoolVal(doc) : falseVals.BoolVal(doc);
        }

        public override bool BytesVal(int doc, BytesRefBuilder target)
        {
            return ifVals.BoolVal(doc) ? trueVals.BytesVal(doc, target) : falseVals.BytesVal(doc, target);
        }

        public override object ObjectVal(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.ObjectVal(doc) : falseVals.ObjectVal(doc);
        }

        public override bool Exists(int doc)
        {
            return ifVals.BoolVal(doc) ? trueVals.Exists(doc) : falseVals.Exists(doc);
        }

        public override ValueFiller GetValueFiller()
        {
            // TODO: we need types of trueSource / falseSource to handle this
            // for now, use float.
            return base.GetValueFiller();
        }

        public override string ToString(int doc)
        {
            return "if(" + ifVals.ToString(doc) + ',' + trueVals.ToString(doc) + ',' + falseVals.ToString(doc) + ')';
        }

        private readonly FunctionValues ifVals;
        private readonly FunctionValues trueVals;
        private readonly FunctionValues falseVals;
        public AnonymousFunctionValues(FunctionValues ifVals, FunctionValues trueVals, FunctionValues falseVals)
        {
            this.ifVals = ifVals;
            this.trueVals = trueVals;
            this.falseVals = falseVals;
        }
    }

    public override string Description()
    {
        return "if(" + ifSource.Description() + ',' + trueSource.Description() + ',' + falseSource + ')';
    }

    public override int GetHashCode()
    {
        int h = ifSource.GetHashCode();
        h = h * 31 + trueSource.GetHashCode();
        h = h * 31 + falseSource.GetHashCode();
        return h;
    }

    public override bool Equals(object o)
    {
        if (!(o is IfFunction))
            return false;
        IfFunction other = (IfFunction)(o);
        return ifSource.Equals(other.ifSource) && trueSource.Equals(other.trueSource) && falseSource.Equals(other.falseSource);
    }

    public override void CreateWeight(Dictionary<object, object> context, IndexSearcher searcher)
    {
        ifSource.CreateWeight(context, searcher);
        trueSource.CreateWeight(context, searcher);
        falseSource.CreateWeight(context, searcher);
    }
}