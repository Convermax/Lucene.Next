using static Org.Apache.Lucene.Index.MergePolicy;
using Org.Apache.Lucene.Tests.Index;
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
public class TestUpgradeIndexMergePolicy : BaseMergePolicyTestCase
{
    public override MergePolicy MergePolicy()
    {
        TieredMergePolicy @in = NewTieredMergePolicy();
        // Avoid low values of the max merged segment size which prevent this merge policy from
        // scaling well
        @in.SetMaxMergedSegmentMB(TestUtil.NextInt(Random(), 1024, 10 * 1024));
        return new UpgradeIndexMergePolicy(@in);
    }

    protected override void AssertSegmentInfos(MergePolicy policy, SegmentInfos infos)
    {
    }

    protected override void AssertMerge(MergePolicy policy, Org.Apache.Lucene.Index.MergePolicy.MergeSpecification merge)
    {
    }
}