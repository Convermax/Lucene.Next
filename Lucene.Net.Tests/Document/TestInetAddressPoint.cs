using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Document;
public class TestInetAddressPoint : LuceneTestCase
{
    /// <summary>
    /// Add a single address and search for it
    /// </summary>
    public virtual void TestBasics()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a doc with an address
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        IPAddress address = InetAddress.GetByName("1.2.3.4");
        document.Add(new InetAddressPoint("field", address));
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(1, searcher.Count(InetAddressPoint.NewExactQuery("field", address)));
        AssertEquals(1, searcher.Count(InetAddressPoint.NewPrefixQuery("field", address, 24)));
        AssertEquals(1, searcher.Count(InetAddressPoint.NewRangeQuery("field", InetAddress.GetByName("1.2.3.3"), InetAddress.GetByName("1.2.3.5"))));
        AssertEquals(1, searcher.Count(InetAddressPoint.NewSetQuery("field", InetAddress.GetByName("1.2.3.4"))));
        AssertEquals(1, searcher.Count(InetAddressPoint.NewSetQuery("field", InetAddress.GetByName("1.2.3.4"), InetAddress.GetByName("1.2.3.5"))));
        AssertEquals(0, searcher.Count(InetAddressPoint.NewSetQuery("field", InetAddress.GetByName("1.2.3.3"))));
        AssertEquals(0, searcher.Count(InetAddressPoint.NewSetQuery("field")));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Add a single address and search for it
    /// </summary>
    public virtual void TestBasicsV6()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // add a doc with an address
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        IPAddress address = InetAddress.GetByName("fec0::f66d");
        document.Add(new InetAddressPoint("field", address));
        writer.AddDocument(document);
        // search and verify we found our doc
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(1, searcher.Count(InetAddressPoint.NewExactQuery("field", address)));
        AssertEquals(1, searcher.Count(InetAddressPoint.NewPrefixQuery("field", address, 64)));
        AssertEquals(1, searcher.Count(InetAddressPoint.NewRangeQuery("field", InetAddress.GetByName("fec0::f66c"), InetAddress.GetByName("fec0::f66e"))));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestToString()
    {
        AssertEquals("InetAddressPoint <field:1.2.3.4>", new InetAddressPoint("field", InetAddress.GetByName("1.2.3.4")).ToString());
        AssertEquals("InetAddressPoint <field:1.2.3.4>", new InetAddressPoint("field", InetAddress.GetByName("::FFFF:1.2.3.4")).ToString());
        AssertEquals("InetAddressPoint <field:[fdc8:57ed:f042:ad1:f66d:4ff:fe90:ce0c]>", new InetAddressPoint("field", InetAddress.GetByName("fdc8:57ed:f042:0ad1:f66d:4ff:fe90:ce0c")).ToString());
        AssertEquals("field:[1.2.3.4 TO 1.2.3.4]", InetAddressPoint.NewExactQuery("field", InetAddress.GetByName("1.2.3.4")).ToString());
        AssertEquals("field:[0:0:0:0:0:0:0:1 TO 0:0:0:0:0:0:0:1]", InetAddressPoint.NewExactQuery("field", InetAddress.GetByName("::1")).ToString());
        AssertEquals("field:[1.2.3.0 TO 1.2.3.255]", InetAddressPoint.NewPrefixQuery("field", InetAddress.GetByName("1.2.3.4"), 24).ToString());
        AssertEquals("field:[fdc8:57ed:f042:ad1:0:0:0:0 TO fdc8:57ed:f042:ad1:ffff:ffff:ffff:ffff]", InetAddressPoint.NewPrefixQuery("field", InetAddress.GetByName("fdc8:57ed:f042:0ad1:f66d:4ff:fe90:ce0c"), 64).ToString());
        AssertEquals("field:{fdc8:57ed:f042:ad1:f66d:4ff:fe90:ce0c}", InetAddressPoint.NewSetQuery("field", InetAddress.GetByName("fdc8:57ed:f042:0ad1:f66d:4ff:fe90:ce0c")).ToString());
    }

    public virtual void TestQueryEquals()
    {
        Query q1, q2;
        q1 = InetAddressPoint.NewRangeQuery("a", InetAddress.GetByName("1.2.3.3"), InetAddress.GetByName("1.2.3.5"));
        q2 = InetAddressPoint.NewRangeQuery("a", InetAddress.GetByName("1.2.3.3"), InetAddress.GetByName("1.2.3.5"));
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(InetAddressPoint.NewRangeQuery("a", InetAddress.GetByName("1.2.3.3"), InetAddress.GetByName("1.2.3.7"))));
        AssertFalse(q1.Equals(InetAddressPoint.NewRangeQuery("b", InetAddress.GetByName("1.2.3.3"), InetAddress.GetByName("1.2.3.5"))));
        q1 = InetAddressPoint.NewPrefixQuery("a", InetAddress.GetByName("1.2.3.3"), 16);
        q2 = InetAddressPoint.NewPrefixQuery("a", InetAddress.GetByName("1.2.3.3"), 16);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(InetAddressPoint.NewPrefixQuery("a", InetAddress.GetByName("1.1.3.5"), 16)));
        AssertFalse(q1.Equals(InetAddressPoint.NewPrefixQuery("a", InetAddress.GetByName("1.2.3.5"), 24)));
        q1 = InetAddressPoint.NewExactQuery("a", InetAddress.GetByName("1.2.3.3"));
        q2 = InetAddressPoint.NewExactQuery("a", InetAddress.GetByName("1.2.3.3"));
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(InetAddressPoint.NewExactQuery("a", InetAddress.GetByName("1.2.3.5"))));
        q1 = InetAddressPoint.NewSetQuery("a", InetAddress.GetByName("1.2.3.3"), InetAddress.GetByName("1.2.3.5"));
        q2 = InetAddressPoint.NewSetQuery("a", InetAddress.GetByName("1.2.3.3"), InetAddress.GetByName("1.2.3.5"));
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(InetAddressPoint.NewSetQuery("a", InetAddress.GetByName("1.2.3.3"), InetAddress.GetByName("1.2.3.7"))));
    }

    public virtual void TestPrefixQuery()
    {
        AssertEquals(InetAddressPoint.NewRangeQuery("a", InetAddress.GetByName("1.2.3.0"), InetAddress.GetByName("1.2.3.255")), InetAddressPoint.NewPrefixQuery("a", InetAddress.GetByName("1.2.3.127"), 24));
        AssertEquals(InetAddressPoint.NewRangeQuery("a", InetAddress.GetByName("1.2.3.128"), InetAddress.GetByName("1.2.3.255")), InetAddressPoint.NewPrefixQuery("a", InetAddress.GetByName("1.2.3.213"), 25));
        AssertEquals(InetAddressPoint.NewRangeQuery("a", InetAddress.GetByName("2001::a000:0"), InetAddress.GetByName("2001::afff:ffff")), InetAddressPoint.NewPrefixQuery("a", InetAddress.GetByName("2001::a6bd:fc80"), 100));
    }

    public virtual void TestNextUp()
    {
        AssertEquals(InetAddress.GetByName("::1"), InetAddressPoint.NextUp(InetAddress.GetByName("::")));
        AssertEquals(InetAddress.GetByName("::1:0"), InetAddressPoint.NextUp(InetAddress.GetByName("::ffff")));
        AssertEquals(InetAddress.GetByName("1.2.4.0"), InetAddressPoint.NextUp(InetAddress.GetByName("1.2.3.255")));
        AssertEquals(InetAddress.GetByName("0.0.0.0"), InetAddressPoint.NextUp(InetAddress.GetByName("::fffe:ffff:ffff")));
        AssertEquals(InetAddress.GetByName("::1:0:0:0"), InetAddressPoint.NextUp(InetAddress.GetByName("255.255.255.255")));
        ArithmeticException e = ExpectThrows(typeof(ArithmeticException), (() => InetAddressPoint.NextUp(InetAddress.GetByName("ffff:ffff:ffff:ffff:ffff:ffff:ffff:ffff"))));
        AssertEquals("Overflow: there is no greater InetAddress than ffff:ffff:ffff:ffff:ffff:ffff:ffff:ffff", e.GetMessage());
    }

    public virtual void TestNextDown()
    {
        AssertEquals(InetAddress.GetByName("ffff:ffff:ffff:ffff:ffff:ffff:ffff:fffe"), InetAddressPoint.NextDown(InetAddress.GetByName("ffff:ffff:ffff:ffff:ffff:ffff:ffff:ffff")));
        AssertEquals(InetAddress.GetByName("::ffff"), InetAddressPoint.NextDown(InetAddress.GetByName("::1:0")));
        AssertEquals(InetAddress.GetByName("1.2.3.255"), InetAddressPoint.NextDown(InetAddress.GetByName("1.2.4.0")));
        AssertEquals(InetAddress.GetByName("::fffe:ffff:ffff"), InetAddressPoint.NextDown(InetAddress.GetByName("0.0.0.0")));
        AssertEquals(InetAddress.GetByName("255.255.255.255"), InetAddressPoint.NextDown(InetAddress.GetByName("::1:0:0:0")));
        ArithmeticException e = ExpectThrows(typeof(ArithmeticException), (() => InetAddressPoint.NextDown(InetAddress.GetByName("::"))));
        AssertEquals("Underflow: there is no smaller InetAddress than 0:0:0:0:0:0:0:0", e.GetMessage());
    }
}