using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Util;
public class TestIntArrayDocIdSet : BaseDocIdSetTestCase<IntArrayDocIdSet>
{
    public override IntArrayDocIdSet CopyOf(Org.Apache.Lucene.Util.BitSet bs, int length)
    {
        int[] docs = new int[0];
        int l = 0;
        for (int i = bs.NextSetBit(0); i != -1; i = bs.NextSetBit(i + 1))
        {
            docs = ArrayUtil.Grow(docs, length + 1);
            docs[l++] = i;
        }

        docs = ArrayUtil.Grow(docs, length + 1);
        docs[l] = DocIdSetIterator.NO_MORE_DOCS;
        return new IntArrayDocIdSet(docs, l);
    }
}