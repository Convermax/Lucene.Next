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
public class TestScandinavianNormalizationFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestDefault()
    {
        TokenStream stream = WhitespaceMockTokenizer("räksmörgås_ae_oe_aa_oo_ao_AE_OE_AA_OO_AO");
        stream = TokenFilterFactory("ScandinavianNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ræksmørgås_æ_ø_å_ø_å_Æ_Ø_Å_Ø_Å" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("ScandinavianNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue("Got " + expected.GetMessage(), expected.GetMessage().Contains("Unknown parameters"));
    }
}