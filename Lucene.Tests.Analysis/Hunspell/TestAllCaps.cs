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

namespace Lucene.Analysis.Hunspell;
public class TestAllCaps : StemmerTestBase
{
    [BeforeClass]
    public static void BeforeClass()
    {
        Init("allcaps.aff", "allcaps.dic");
    }

    public virtual void TestGood()
    {
        AssertStemsTo("OpenOffice.org", "OpenOffice.org");
        AssertStemsTo("UNICEF's", "UNICEF");
        AssertStemsTo("L'Afrique", "Afrique");
        AssertStemsTo("L'AFRIQUE", "Afrique");
        // Hunspell returns these title-cased stems, so for consistency we do, too
        AssertStemsTo("OPENOFFICE.ORG", "Openoffice.org");
        AssertStemsTo("UNICEF'S", "Unicef");
    }

    public virtual void TestWrong()
    {
        // "hunspell -s" still stems them
        AssertStemsTo("Openoffice.org", "Openoffice.org");
        AssertStemsTo("Unicef", "Unicef");
        AssertStemsTo("Unicef's", "Unicef");
    }
}