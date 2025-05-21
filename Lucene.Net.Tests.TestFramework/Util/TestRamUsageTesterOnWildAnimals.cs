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

namespace Org.Apache.Lucene.Tests.Util;
public class TestRamUsageTesterOnWildAnimals : LuceneTestCase
{
    public class ListElement
    {
        internal ListElement next;
    }

    public virtual void TestOverflowMaxChainLength()
    {
        int UPPERLIMIT = AtLeast(10000);
        int lower = 0;
        int upper = UPPERLIMIT;
        while (lower + 1 < upper)
        {
            int mid = (lower + upper) / 2;
            try
            {
                ListElement first = new ListElement();
                ListElement last = first;
                for (int i = 0; i < mid; i++)
                {
                    last = (last.next = new ListElement());
                }

                // cause SOE or pass.
                RamUsageTester.RamUsed(first);
                lower = mid;
            }
            catch (StackOverflowException e)
            {
                upper = mid;
            }
        }

        if (lower + 1 < UPPERLIMIT)
        {
            DummyAssert.Fail("Max object chain length till stack overflow: " + lower);
        }
    }
}