using Lucene.Index;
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
using System.IO;

namespace Lucene.Codecs.Compressing;
public class MatchingReaders
{
    /// <summary>
    /// {@link SegmentReader}s that have identical field name/number mapping, so their stored fields
    /// and term vectors may be bulk merged.
    /// </summary>
    public readonly bool[] matchingReaders;
    /// <summary>
    /// How many {@link #matchingReaders} are set.
    /// </summary>
    internal readonly int count;
    public MatchingReaders(MergeState mergeState)
    {
        // If the i'th reader is a SegmentReader and has
        // identical fieldName -> number mapping, then this
        // array will be non-null at position i:
        int numReaders = mergeState.maxDocs.Length;
        int matchedCount = 0;
        matchingReaders = new bool[numReaders];
            for (int i = 0; i < numReaders; i++)
            {
                foreach (FieldInfo fi in mergeState.fieldInfos[i])
                {
                    FieldInfo other = mergeState.mergeFieldInfos.FieldInfo(fi.number);
                    if (other == null || !other.name.Equals(fi.name))
                {
                        goto nextReader;
                    }
                }

                matchingReaders[i] = true;
                matchedCount++;
        nextReader:;

            }

        this.count = matchedCount;
        if (mergeState.infoStream.IsEnabled("SM"))
        {
            mergeState.infoStream.Message("SM", "merge store matchedCount=" + count + " vs " + numReaders);
            if (count != numReaders)
            {
                mergeState.infoStream.Message("SM", "" + (numReaders - count) + " non-bulk merges");
            }
        }
    }
}