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
public sealed class CompetitiveImpactAccumulator
{
    // We speed up accumulation for common norm values with this array that maps
    // norm values in -128..127 to the maximum frequency observed for these norm
    // values
    private readonly int[] maxFreqs;
    // This TreeSet stores competitive (freq,norm) pairs for norm values that fall
    // outside of -128..127. It is always empty with the default similarity, which
    // encodes norms as bytes.
    private readonly TreeSet<Impact> otherFreqNormPairs;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public CompetitiveImpactAccumulator()
    {
        maxFreqs = new int[256];
        otherFreqNormPairs = new TreeSet<Impact>(WrapperUtils.Create<Impact>((o1, o2) =>
        {
            // greater freqs compare greater
            int cmp = o1.freq.CompareTo(o2.freq);
            if (cmp == 0)
            {
                // greater norms compare lower
                cmp = LongUtils.CompareUnsigned(o2.norm, o1.norm);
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
        if (Asserts.Enabled && !(AssertConsistent()))
            throw new InvalidOperationException("AssertConsistent()");
    }

    /// <summary>
    /// Accumulate a (freq,norm) pair, updating this structure if there is no equivalent or more
    /// competitive entry already.
    /// </summary>
    public void Add(int freq, long norm)
    {
        if (norm >= byte.MinValue && norm <= byte.MaxValue)
        {
            int index = (int)(uint)((byte)(norm));
            maxFreqs[index] = Math.Max(maxFreqs[index], freq);
        }
        else
        {
            Add(new Impact(freq, norm), otherFreqNormPairs);
        }

        if (Asserts.Enabled && !(AssertConsistent()))
            throw new InvalidOperationException("AssertConsistent()");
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

        foreach (Impact entry in acc.otherFreqNormPairs)
        {
            Add(entry, otherFreqNormPairs);
        }

        if (Asserts.Enabled && !(AssertConsistent()))
            throw new InvalidOperationException("AssertConsistent()");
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
        if (Asserts.Enabled && !(AssertConsistent()))
            throw new InvalidOperationException("AssertConsistent()");
    }

    /// <summary>
    /// Get the set of competitive freq and norm pairs, ordered by increasing freq and norm.
    /// </summary>
    public IReadOnlyList<Impact> GetCompetitiveFreqNormPairs()
    {
        List<Impact> impacts = new List<Impact>();
        int maxFreqForLowerNorms = 0;
        for (int i = 0; i < maxFreqs.Length; ++i)
        {
            int maxFreq = maxFreqs[i];
            if (maxFreq > maxFreqForLowerNorms)
            {
                impacts.Add(new Impact(maxFreq, (byte)(i)));
                maxFreqForLowerNorms = maxFreq;
            }
        }

        if (otherFreqNormPairs.IsEmpty())
        {
            // Common case: all norms are bytes
            return impacts;
        }

        TreeSet<Impact> freqNormPairs = new TreeSet<Impact>(this.otherFreqNormPairs);
        foreach (Impact impact in impacts)
        {
            Add(impact, freqNormPairs);
        }

        return ListUtils.CopyOf(freqNormPairs);
    }

    private void Add(Impact newEntry, TreeSet<Impact> freqNormPairs)
    {
        Impact next = freqNormPairs.Ceiling(newEntry);
        if (next == null)
        {
            // nothing is more competitive
            freqNormPairs.Add(newEntry);
        }
        else if (LongUtils.CompareUnsigned(next.norm, newEntry.norm) <= 0)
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
        List<Impact> toRemove = new List<Impact>();
        var set = freqNormPairs.HeadSet(newEntry, false);
        for (IEnumerator<Impact> it = set.Reverse().GetEnumerator(); it.MoveNext();)
        {
            Impact entry = it.Current;
            if (LongUtils.CompareUnsigned(entry.norm, newEntry.norm) >= 0)
            {
                // less competitive
                //it.Remove();
                toRemove.Add(entry);
            }
            else
            {
                // lesser freq but better norm, further entries are not comparable
                break;
            }
        }
        foreach(var item in toRemove)
        {
            freqNormPairs.Remove(item);
        }
    }

    public override string ToString()
    {
        return new List<Impact>(GetCompetitiveFreqNormPairs()).ToString();
    }

    // Only called by assertions
    private bool AssertConsistent()
    {
        int previousFreq = 0;
        long previousNorm = 0;
        foreach (Impact impact in otherFreqNormPairs)
        {
            if (Asserts.Enabled && !(impact.norm < byte.MinValue || impact.norm > byte.MaxValue))
                throw new InvalidOperationException("impact.norm<byte.MinValue||impact.norm>byte.MaxValue");
            if (Asserts.Enabled && !(previousFreq < impact.freq))
                throw new InvalidOperationException("previousFreq<impact.freq");
            if (Asserts.Enabled && !(LongUtils.CompareUnsigned(previousNorm, impact.norm) < 0))
                throw new InvalidOperationException("Long.CompareUnsigned(previousNorm,impact.norm)<0");
            previousFreq = impact.freq;
            previousNorm = impact.norm;
        }

        return true;
    }
}