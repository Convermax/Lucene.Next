using Lucene.Analysis.Standard;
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

namespace Lucene.Analysis;
public class TestAbstractAnalysisFactory : LuceneTestCase
{
    public virtual void TestLookupTokenizerSPIName()
    {
        AssertEquals("standard", AnalysisSPILoader<StandardTokenizerFactory>.LookupSPIName(typeof(StandardTokenizerFactory)));
        AssertEquals("standard", TokenizerFactory.FindSPIName(typeof(StandardTokenizerFactory)));
    }

    public virtual void TestLookupCharFilterSPIName()
    {
        AssertEquals("fake", AnalysisSPILoader<FakeCharFilterFactory>.LookupSPIName(typeof(FakeCharFilterFactory)));
        AssertEquals("fake", CharFilterFactory.FindSPIName(typeof(FakeCharFilterFactory)));
    }

    public virtual void TestLookupTokenFilterSPIName()
    {
        AssertEquals("fake", AnalysisSPILoader<FakeTokenFilterFactory>.LookupSPIName(typeof(FakeTokenFilterFactory)));
        AssertEquals("fake", TokenFilterFactory.FindSPIName(typeof(FakeTokenFilterFactory)));
    }
}