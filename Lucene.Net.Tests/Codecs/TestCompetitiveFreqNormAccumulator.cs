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

namespace Org.Apache.Lucene.Codecs;
public class TestCompetitiveFreqNormAccumulator : LuceneTestCase
{
    public virtual void TestBasics()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        HashSet<Org.Apache.Lucene.Index.Impact> expected = new TreeSet(Comparator.ComparingInt(((i) => i.freq)));
        acc.Add(3, 5);
        expected.Add(new Org.Apache.Lucene.Index.Impact(3, 5));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(6, 11);
        expected.Add(new Org.Apache.Lucene.Index.Impact(6, 11));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(10, 13);
        expected.Add(new Org.Apache.Lucene.Index.Impact(10, 13));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(1, 2);
        expected.Add(new Org.Apache.Lucene.Index.Impact(1, 2));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(7, 9);
        expected.Remove(new Org.Apache.Lucene.Index.Impact(6, 11));
        expected.Add(new Org.Apache.Lucene.Index.Impact(7, 9));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(8, 2);
        expected.Clear();
        expected.Add(new Org.Apache.Lucene.Index.Impact(10, 13));
        expected.Add(new Org.Apache.Lucene.Index.Impact(8, 2));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
    }

    public virtual void TestExtremeNorms()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        HashSet<Org.Apache.Lucene.Index.Impact> expected = new TreeSet(Comparator.ComparingInt(((i) => i.freq)));
        acc.Add(3, 5);
        expected.Add(new Org.Apache.Lucene.Index.Impact(3, 5));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(10, 10000);
        expected.Add(new Org.Apache.Lucene.Index.Impact(10, 10000));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(5, 200);
        expected.Add(new Org.Apache.Lucene.Index.Impact(5, 200));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(20, -100);
        expected.Add(new Org.Apache.Lucene.Index.Impact(20, -100));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(30, -3);
        expected.Add(new Org.Apache.Lucene.Index.Impact(30, -3));
        AssertEquals(List.CopyOf(expected), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
    }

    public virtual void TestCopy()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        CompetitiveImpactAccumulator copiedAcc = new CompetitiveImpactAccumulator();
        CompetitiveImpactAccumulator mergedAcc = new CompetitiveImpactAccumulator();
        acc.Add(3, 5);
        copiedAcc.Copy(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.AddAll(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
        acc.Add(10, 10000);
        copiedAcc.Copy(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.Clear();
        mergedAcc.AddAll(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
        acc.Add(5, 200);
        copiedAcc.Copy(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.Clear();
        mergedAcc.AddAll(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
        acc.Add(20, -100);
        copiedAcc.Copy(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.Clear();
        mergedAcc.AddAll(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
        acc.Add(30, -3);
        copiedAcc.Copy(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.Clear();
        mergedAcc.AddAll(acc);
        AssertEquals(List.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), List.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
    }

    public virtual void TestOmitFreqs()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        acc.Add(1, 5);
        acc.Add(1, 7);
        acc.Add(1, 4);
        AssertEquals(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(1, 4)), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
    }

    public virtual void TestOmitNorms()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        acc.Add(5, 1);
        acc.Add(7, 1);
        acc.Add(4, 1);
        AssertEquals(Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(7, 1)), List.CopyOf(acc.GetCompetitiveFreqNormPairs()));
    }
}