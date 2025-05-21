using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Tests.Index;
public class TestForceMergePolicy : LuceneTestCase
{
    public virtual void TestForceMergePolicy()
    {
        MergePolicy mp = new ForceMergePolicy(null);
        AssertNull(mp.FindMerges(null, (SegmentInfos)(null), null));
    }
}