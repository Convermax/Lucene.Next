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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public class TestTimSorter : BaseSortTestCase
{
    public TestTimSorter() : base(true)
    {
    }

    public override Org.Apache.Lucene.Index.Sorter NewSorter(Org.Apache.Lucene.Util.BaseSortTestCase.Entry[] arr)
    {
        return new ArrayTimSorter(arr, Comparator.NaturalOrder(), TestUtil.NextInt(Random(), 0, arr.Length));
    }
}