using Lucene.Tests.Util;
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
using System.Reflection;

namespace Lucene.Queries.Spans;
public class TestFilterSpans : LuceneTestCase
{
    public virtual void TestOverrides()
    {
        // verify that all methods of Spans are overridden by FilterSpans,
        foreach (MethodInfo m in typeof(FilterSpans).GetMethods())
        {
            if (m.DeclaringType == typeof(Spans))
            {
                Fail("method " + m.Name + " not overridden!");
            }
        }
    }
}