using Org.Apache.Lucene.Index;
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
public sealed class CompetitiveImpactAccumulator
{
    // We speed up accumulation for common norm values with this array that maps
    // norm values in -128..127 to the maximum frequency observed for these norm
    // values
    private readonly int[] maxFreqs;
    // This TreeSet stores competitive (freq,norm) pairs for norm values that fall
    // outside of -128..127. It is always empty with the default similarity, which
    // encodes norms as bytes.
    private readonly TreeSet<Org.Apache.Lucene.Index.Impact> otherFreqNormPairs;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public CompetitiveImpactAccumulator()
    {
        maxFreqs = new int[256];
        otherFreqNormPairs = new TreeSet(((o1, o2) =>
        {
            // greater freqs compare greater
            int cmp = Integer.Compare(o1.freq, o2.freq);
            if (cmp == 0)
            {
                // greater norms compare lower
                cmp = Long.CompareUnsigned(o2.norm, o1.norm);
            }

            return cmp;
        }));
    }

    /// <summary>
    /// Reset to the same state it was in after creation.
    /// </summary>
    public void Clear()
    {
        DummyArrays.Fill(maxFreqs, 0);
        otherFreqNormPairs.Clear();
        if (!(AssertConsistent()))
            Debug.Fail("AssertConsistent()");
    }

    /// <summary>
    /// Accumulate a (freq,norm) pair, updating this structure if there is no equivalent or more
    /// competitive entry already.
    /// </summary>
    public void Add(int freq, long norm)
    {
        if (norm >= byte.MinValue && norm <= byte.MaxValue)
        {
            int index = (uint)((byte)(norm));
            maxFreqs[index] = Math.Max(maxFreqs[index], freq);
        }
        else
        {
            Add(new Org.Apache.Lucene.Index.Impact(freq, norm), otherFreqNormPairs);
        }

        if (!(AssertConsistent()))
            Debug.Fail("AssertConsistent()");
    }

    /// <summary>
    /// Merge {@code acc} into this.
    /// </summary>
    public void AddAll(CompetitiveImpactAccumulator acc)
    {
        int[] maxFreqs = this.maxFreqs;
        int[] otherMaxFreqs = acc.maxFreqs;
        for (int i = 0; i < maxFreqs.Length; ++i)
        {
            maxFreqs[i] = Math.Max(maxFreqs[i], otherMaxFreqs[i]);
        }

        foreach (Org.Apache.Lucene.Index.Impact entry in acc.otherFreqNormPairs)
        {
            Add(entry, otherFreqNormPairs);
        }

        if (!(AssertConsistent()))
            Debug.Fail("AssertConsistent()");
    }

    /// <summary>
    /// Replace the content of this {@code acc} with the provided {@code acc}.
    /// </summary>
    public void Copy(CompetitiveImpactAccumulator acc)
    {
        int[] maxFreqs = this.maxFreqs;
        int[] otherMaxFreqs = acc.maxFreqs;
        Array.Copy(otherMaxFreqs, 0, maxFreqs, 0, maxFreqs.Length);
        otherFreqNormPairs.Clear();
        otherFreqNormPairs.AddAll(acc.otherFreqNormPairs);
        if (!(AssertConsistent()))
            Debug.Fail("AssertConsistent()");
    }

    /// <summary>
    /// Get the set of competitive freq and norm pairs, ordered by increasing freq and norm.
    /// </summary>
    public IList<Org.Apache.Lucene.Index.Impact> GetCompetitiveFreqNormPairs()
    {
        IList<Org.Apache.Lucene.Index.Impact> impacts = new List();
        int maxFreqForLowerNorms = 0;
        for (int i = 0; i < maxFreqs.Length; ++i)
        {
            int maxFreq = maxFreqs[i];
            if (maxFreq > maxFreqForLowerNorms)
            {
                impacts.Add(new Org.Apache.Lucene.Index.Impact(maxFreq, (byte)(i)));
                maxFreqForLowerNorms = maxFreq;
            }
        }

        if (otherFreqNormPairs.IsEmpty())
        {
            // Common case: all norms are bytes
            return impacts;
        }

        TreeSet<Org.Apache.Lucene.Index.Impact> freqNormPairs = new TreeSet(this.otherFreqNormPairs);
        foreach (Org.Apache.Lucene.Index.Impact impact in impacts)
        {
            Add(impact, freqNormPairs);
        }

        return List.CopyOf(freqNormPairs);
    }

    private void Add(Org.Apache.Lucene.Index.Impact newEntry, TreeSet<Org.Apache.Lucene.Index.Impact> freqNormPairs)
    {
        Org.Apache.Lucene.Index.Impact next = freqNormPairs.Ceiling(newEntry);
        if (next == null)
        {
            // nothing is more competitive
            freqNormPairs.Add(newEntry);
        }
        else if (Long.CompareUnsigned(next.norm, newEntry.norm) <= 0)
        {
            // we already have this entry or more competitive entries in the tree
            return;
        }
        else
        {
            // some entries have a greater freq but a less competitive norm, so we
            // don't know which one will trigger greater scores, still add to the tree
            freqNormPairs.Add(newEntry);
        }

        for (IEnumerator<Org.Apache.Lucene.Index.Impact> it = freqNormPairs.HeadSet(newEntry, false).DescendingIterator(); it.HasNext();)
        {
            Org.Apache.Lucene.Index.Impact entry = it.Next();
            if (Long.CompareUnsigned(entry.norm, newEntry.norm) >= 0)
            {
                // less competitive
                it.Remove();
            }
            else
            {
                // lesser freq but better norm, further entries are not comparable
                break;
            }
        }
    }

    public override string ToString()
    {
        return new List(GetCompetitiveFreqNormPairs()).ToString();
    }

    // Only called by assertions
    private bool AssertConsistent()
    {
        int previousFreq = 0;
        long previousNorm = 0;
        foreach (Org.Apache.Lucene.Index.Impact impact in otherFreqNormPairs)
        {
            if (!(impact.norm < byte.MinValue || impact.norm > byte.MaxValue))
                Debug.Fail("impact.norm<byte.MinValue||impact.norm>byte.MaxValue");
            if (!(previousFreq < impact.freq))
                Debug.Fail("previousFreq<impact.freq");
            if (!(Long.CompareUnsigned(previousNorm, impact.norm) < 0))
                Debug.Fail("Long.CompareUnsigned(previousNorm,impact.norm)<0");
            previousFreq = impact.freq;
            previousNorm = impact.norm;
        }

        return true;
    }
}