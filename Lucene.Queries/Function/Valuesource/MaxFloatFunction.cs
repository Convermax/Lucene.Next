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
public class MaxFloatFunction : MultiFloatFunction
{
    public MaxFloatFunction(ValueSource[] sources) : base(sources)
    {
    }

    protected override string Name()
    {
        return "max";
    }

    protected override float Func(int doc, FunctionValues[] valsArr)
    {
        bool noneFound = true;
        float val = Float.NEGATIVE_INFINITY;
        foreach (FunctionValues vals in valsArr)
        {
            if (vals.Exists(doc))
            {
                noneFound = false;
                val = Math.Max(vals.FloatVal(doc), val);
            }
        }

        if (noneFound)
        {
            return 0.0F;
        }

        return val;
    }

    /// <summary>
    /// True if <em>any</em> of the specified <code>values</code> {@link FunctionValues#exists} for the
    /// specified doc, else false.
    /// </summary>
    /// <remarks>@seeMultiFunction#anyExists</remarks>
    protected override bool Exists(int doc, FunctionValues[] valsArr)
    {
        return MultiFunction.AnyExists(doc, valsArr);
    }
}