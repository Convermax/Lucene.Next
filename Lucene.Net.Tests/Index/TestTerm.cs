using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestTerm : LuceneTestCase
{
    public virtual void TestEquals()
    {
        Term @base = new Term("same", "same");
        Term same = new Term("same", "same");
        Term differentField = new Term("different", "same");
        Term differentText = new Term("same", "different");
        string differentType = "AString";
        AssertEquals(@base, @base);
        AssertEquals(@base, same);
        AssertFalse(@base.Equals(differentField));
        AssertFalse(@base.Equals(differentText));
        AssertFalse(@base.Equals(differentType));
    }
}