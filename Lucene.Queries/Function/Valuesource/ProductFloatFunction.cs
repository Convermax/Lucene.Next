using Lucene.Queries.Function;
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
public class ProductFloatFunction : MultiFloatFunction
{
    public ProductFloatFunction(ValueSource[] sources) : base(sources)
    {
    }

    protected override string Name()
    {
        return "product";
    }

    protected override float Func(int doc, FunctionValues[] valsArr)
    {
        float val = 1.0F;
        foreach (FunctionValues vals in valsArr)
        {
            val *= vals.FloatVal(doc);
        }

        return val;
    }
}