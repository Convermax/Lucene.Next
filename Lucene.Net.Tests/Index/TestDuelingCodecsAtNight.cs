using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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
[SuppressCodecs("Direct")]
public class TestDuelingCodecsAtNight : TestDuelingCodecs
{
    // use a big number of documents
    public virtual void TestBigEquals()
    {
        int numdocs = AtLeast(2000);
        CreateRandomIndex(numdocs, leftWriter, seed);
        CreateRandomIndex(numdocs, rightWriter, seed);
        leftReader = leftWriter.GetReader();
        rightReader = rightWriter.GetReader();
        AssertReaderEquals(info, leftReader, rightReader);
    }
}