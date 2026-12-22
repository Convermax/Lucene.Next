using Lucene.Tests.Util;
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

namespace Lucene.Codecs;
public class TestCompetitiveFreqNormAccumulator : LuceneTestCase
{
    public virtual void TestBasics()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        ISet<Lucene.Codecs.Impact> expected = new TreeSet<Impact>(Comparator.ComparingInt<Impact>(((i) => i.freq)));
        acc.Add(3, 5);
        expected.Add(new Lucene.Codecs.Impact(3, 5));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(6, 11);
        expected.Add(new Lucene.Codecs.Impact(6, 11));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(10, 13);
        expected.Add(new Lucene.Codecs.Impact(10, 13));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(1, 2);
        expected.Add(new Lucene.Codecs.Impact(1, 2));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(7, 9);
        expected.Remove(new Lucene.Codecs.Impact(6, 11));
        expected.Add(new Lucene.Codecs.Impact(7, 9));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(8, 2);
        expected.Clear();
        expected.Add(new Lucene.Codecs.Impact(10, 13));
        expected.Add(new Lucene.Codecs.Impact(8, 2));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
    }

    public virtual void TestExtremeNorms()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        ISet<Lucene.Codecs.Impact> expected = new TreeSet<Impact>(Comparator.ComparingInt<Impact>(((i) => i.freq)));
        acc.Add(3, 5);
        expected.Add(new Lucene.Codecs.Impact(3, 5));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(10, 10000);
        expected.Add(new Lucene.Codecs.Impact(10, 10000));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(5, 200);
        expected.Add(new Lucene.Codecs.Impact(5, 200));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(20, -100);
        expected.Add(new Lucene.Codecs.Impact(20, -100));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        acc.Add(30, -3);
        expected.Add(new Lucene.Codecs.Impact(30, -3));
        AssertEquals(ListUtils.CopyOf(expected), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
    }

    public virtual void TestCopy()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        CompetitiveImpactAccumulator copiedAcc = new CompetitiveImpactAccumulator();
        CompetitiveImpactAccumulator mergedAcc = new CompetitiveImpactAccumulator();
        acc.Add(3, 5);
        copiedAcc.Copy(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.AddAll(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
        acc.Add(10, 10000);
        copiedAcc.Copy(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.Clear();
        mergedAcc.AddAll(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
        acc.Add(5, 200);
        copiedAcc.Copy(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.Clear();
        mergedAcc.AddAll(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
        acc.Add(20, -100);
        copiedAcc.Copy(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.Clear();
        mergedAcc.AddAll(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
        acc.Add(30, -3);
        copiedAcc.Copy(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
        mergedAcc.Clear();
        mergedAcc.AddAll(acc);
        AssertEquals(ListUtils.CopyOf(copiedAcc.GetCompetitiveFreqNormPairs()), ListUtils.CopyOf(mergedAcc.GetCompetitiveFreqNormPairs()));
    }

    public virtual void TestOmitFreqs()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        acc.Add(1, 5);
        acc.Add(1, 7);
        acc.Add(1, 4);
        AssertEquals(Collections.SingletonList(new Lucene.Codecs.Impact(1, 4)), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
    }

    public virtual void TestOmitNorms()
    {
        CompetitiveImpactAccumulator acc = new CompetitiveImpactAccumulator();
        acc.Add(5, 1);
        acc.Add(7, 1);
        acc.Add(4, 1);
        AssertEquals(Collections.SingletonList(new Lucene.Codecs.Impact(7, 1)), ListUtils.CopyOf(acc.GetCompetitiveFreqNormPairs()));
    }
}