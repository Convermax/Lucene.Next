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

namespace Lucene.Analysis.Miscellaneous;
public class TestLimitTokenCountFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockTokenizer tokenizer = WhitespaceMockTokenizer("A1 B2 C3 D4 E5 F6");
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = new LimitTokenCountFilter(tokenizer, 3, consumeAll);
            AssertTokenStreamContents(stream, new string[] { "A1", "B2", "C3" });
        }
    }

    public virtual void TestIllegalArguments()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new LimitTokenCountFilter(WhitespaceMockTokenizer("A1 B2 C3 D4 E5 F6"), -1);
        }));
    }
}