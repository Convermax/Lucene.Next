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
public class TestFingerprintFilter : BaseTokenStreamTestCase
{
    public virtual void TestDupsAndSorting()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockTokenizer tokenizer = WhitespaceMockTokenizer("B A B E");
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = new FingerprintFilter(tokenizer);
            AssertTokenStreamContents(stream, new string[] { "A B E" });
        }
    }

    public virtual void TestAllDupValues()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockTokenizer tokenizer = WhitespaceMockTokenizer("B2 B2");
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = new FingerprintFilter(tokenizer);
            AssertTokenStreamContents(stream, new string[] { "B2" });
        }
    }

    public virtual void TestMaxFingerprintSize()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockTokenizer tokenizer = WhitespaceMockTokenizer("B2 A1 C3 D4 E5 F6 G7 H1");
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = new FingerprintFilter(tokenizer, 4, ' ');
            AssertTokenStreamContents(stream, new string[] { });
        }
    }

    public virtual void TestCustomSeparator()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockTokenizer tokenizer = WhitespaceMockTokenizer("B2 A1 C3 B2");
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = new FingerprintFilter(tokenizer, FingerprintFilter.DEFAULT_MAX_OUTPUT_TOKEN_SIZE, '_');
            AssertTokenStreamContents(stream, new string[] { "A1_B2_C3" });
        }
    }

    public virtual void TestSingleToken()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockTokenizer tokenizer = WhitespaceMockTokenizer("A1");
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = new FingerprintFilter(tokenizer);
            AssertTokenStreamContents(stream, new string[] { "A1" });
        }
    }

    public virtual void TestEmpty()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockTokenizer tokenizer = WhitespaceMockTokenizer("");
            tokenizer.SetEnableChecks(consumeAll);
            TokenStream stream = new FingerprintFilter(tokenizer);
            AssertTokenStreamContents(stream, new string[0]);
        }
    }
}