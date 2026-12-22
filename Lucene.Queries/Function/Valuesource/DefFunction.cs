using Lucene.Index;
using Lucene.Queries.Function;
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
public class DefFunction : MultiFunction
{
    public DefFunction(IList<ValueSource> sources) : base(sources)
    {
    }

    protected override string Name()
    {
        return "def";
    }

    public override FunctionValues GetValues(IDictionary<object, object> fcontext, LeafReaderContext readerContext)
    {
        return new AnonymousValues(ValsArr(sources, fcontext, readerContext), this);
    }

    private sealed class AnonymousValues : Values
    {
        internal readonly int upto;

        public AnonymousValues(FunctionValues[] valsArr, DefFunction pclass) : base(valsArr, pclass)
        {
            upto = valsArr.Length - 1;
        }

        private FunctionValues Get(int doc)
        {
            for (int i = 0; i < upto; i++)
            {
                FunctionValues vals = valsArr[i];
                if (vals.Exists(doc))
                {
                    return vals;
                }
            }

            return valsArr[upto];
        }

        public override byte ByteVal(int doc)
        {
            return Get(doc).ByteVal(doc);
        }

        public override short ShortVal(int doc)
        {
            return Get(doc).ShortVal(doc);
        }

        public override float FloatVal(int doc)
        {
            return Get(doc).FloatVal(doc);
        }

        public override int IntVal(int doc)
        {
            return Get(doc).IntVal(doc);
        }

        public override long LongVal(int doc)
        {
            return Get(doc).LongVal(doc);
        }

        public override double DoubleVal(int doc)
        {
            return Get(doc).DoubleVal(doc);
        }

        public override string StrVal(int doc)
        {
            return Get(doc).StrVal(doc);
        }

        public override bool BoolVal(int doc)
        {
            return Get(doc).BoolVal(doc);
        }

        public override bool BytesVal(int doc, BytesRefBuilder target)
        {
            return Get(doc).BytesVal(doc, target);
        }

        public override object ObjectVal(int doc)
        {
            return Get(doc).ObjectVal(doc);
        }

        public override bool Exists(int doc)
        {
            // return true if any source is exists?
            foreach (FunctionValues vals in valsArr)
            {
                if (vals.Exists(doc))
                {
                    return true;
                }
            }

            return false;
        }

        public override ValueFiller GetValueFiller()
        {
            // TODO: need ValueSource.type() to determine correct type
            return base.GetValueFiller();
        }
    }
}