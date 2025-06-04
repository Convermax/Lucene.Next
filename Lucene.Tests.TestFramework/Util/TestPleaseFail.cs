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

namespace Lucene.Tests.Util;
public class TestPleaseFail : LuceneTestCase
{
    public virtual void TestFail()
    {
        DummyAssert.AssertNull("(intentional failure)", DummySystem.GetProperty("please.fail"));
    }

    public virtual void TestError()
    {
        if (DummySystem.GetProperty("please.fail") != null)
        {
            throw new Exception("(intentional error)");
        }
    }
}