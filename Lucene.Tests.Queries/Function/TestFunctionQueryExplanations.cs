using Lucene.Queries.Function.Valuesource;
using Lucene.Search;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Function;
public class TestFunctionQueryExplanations : BaseExplanationTestCase
{
    public virtual void TestSimple()
    {
        Query q = new FunctionQuery(new ConstValueSource(5));
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBoost()
    {
        Query q = new BoostQuery(new FunctionQuery(new ConstValueSource(5)), 2);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMapFunction()
    {
        ValueSource rff = new RangeMapFloatFunction(new ConstValueSource(3), 0, 1, 2, 4F);
        Query q = new FunctionQuery(rff);
        Qtest(q, new int[] { 0, 1, 2, 3 });
        AssertEquals("map(const(3.0),0.0,1.0,const(2.0),const(4.0))", rff.Description());
        AssertEquals("map(const(3.0),min=0.0,max=1.0,target=const(2.0),defaultVal=const(4.0))", rff.GetValues(null, null).ToString(123));
        // DefaultValue is null -> defaults to source value
        rff = new RangeMapFloatFunction(new ConstValueSource(3), 0, 1, 2, null);
        AssertEquals("map(const(3.0),0.0,1.0,const(2.0),null)", rff.Description());
        AssertEquals("map(const(3.0),min=0.0,max=1.0,target=const(2.0),defaultVal=null)", rff.GetValues(null, null).ToString(123));
    }
}