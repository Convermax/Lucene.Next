using Lucene.Analysis;
using Lucene.Analysis.Core;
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

namespace Lucene.Analysis.Ga;
public class TestIrishLowerCaseFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test lowercase
    /// </summary>
    public virtual void TestIrishLowerCaseFilter()
    {
        TokenStream stream = WhitespaceMockTokenizer("nAthair tUISCE hARD");
        IrishLowerCaseFilter filter = new IrishLowerCaseFilter(stream);
        AssertTokenStreamContents(filter, new string[] { "n-athair", "t-uisce", "hard" });
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new IrishLowerCaseFilter(tokenizer));
        }
    }
}