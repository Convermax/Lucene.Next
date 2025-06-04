using Lucene.Analysis;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Et;
public class TestEstonianAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new EstonianAnalyzer().Dispose();
    }

    /// <summary>
    /// test stopwords and stemming
    /// </summary>
    public virtual void TestBasics()
    {
        Analyzer a = new EstonianAnalyzer();
        // stemming
        CheckOneTerm(a, "teadaolevalt", "teadaole");
        CheckOneTerm(a, "teadaolevaid", "teadaole");
        CheckOneTerm(a, "teadaolevatest", "teadaole");
        CheckOneTerm(a, "teadaolevail", "teadaole");
        CheckOneTerm(a, "teadaolevatele", "teadaole");
        CheckOneTerm(a, "teadaolevatel", "teadaole");
        CheckOneTerm(a, "teadaolevateks", "teadaole");
        CheckOneTerm(a, "teadaolevate", "teadaole");
        CheckOneTerm(a, "teadaolevaks", "teadaole");
        CheckOneTerm(a, "teadaoleval", "teadaole");
        CheckOneTerm(a, "teadaolevates", "teadaole");
        CheckOneTerm(a, "teadaolevat", "teadaole");
        CheckOneTerm(a, "teadaolevast", "teadaole");
        CheckOneTerm(a, "teadaoleva", "teadaole");
        CheckOneTerm(a, "teadaolevais", "teadaole");
        CheckOneTerm(a, "teadaolevas", "teadaole");
        CheckOneTerm(a, "teadaolevad", "teadaole");
        CheckOneTerm(a, "teadaolevale", "teadaole");
        CheckOneTerm(a, "teadaolevatesse", "teadaole");
        // stopword
        AssertAnalyzesTo(a, "alla", new string[] { });
        a.Dispose();
    }
}