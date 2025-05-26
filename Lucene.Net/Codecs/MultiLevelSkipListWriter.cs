using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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
public abstract class MultiLevelSkipListWriter
{
    /// <summary>
    /// number of levels in this skip list
    /// </summary>
    protected readonly int numberOfSkipLevels;
    /// <summary>
    /// the skip interval in the list with level = 0
    /// </summary>
    private readonly int skipInterval;
    /// <summary>
    /// skipInterval used for level &gt; 0
    /// </summary>
    private readonly int skipMultiplier;
    /// <summary>
    /// for every skip level a different buffer is used
    /// </summary>
    private ByteBuffersDataOutput[] skipBuffer;
    /// <summary>
    /// Length of the window at which the skips are placed on skip level 1
    /// </summary>
    private readonly int windowLength;
    /// <summary>
    /// Creates a {@code MultiLevelSkipListWriter}.
    /// </summary>
    protected MultiLevelSkipListWriter(int skipInterval, int skipMultiplier, int maxSkipLevels, int df)
    {
        this.skipInterval = skipInterval;
        this.skipMultiplier = skipMultiplier;
        // calculate the maximum number of skip levels for this document frequency
        if (df > skipInterval)
        {
            // also make sure it does not exceed maxSkipLevels
            this.numberOfSkipLevels = Math.Min(1 + MathUtil.Log(df / skipInterval, skipMultiplier), maxSkipLevels);
        }
        else
        {
            this.numberOfSkipLevels = 1;
        }

        this.windowLength = Math.ToIntExact(skipInterval * (long)(skipMultiplier));
    }

    /// <summary>
    /// Creates a {@code MultiLevelSkipListWriter}, where {@code skipInterval} and {@code
    /// skipMultiplier} are the same.
    /// </summary>
    protected MultiLevelSkipListWriter(int skipInterval, int maxSkipLevels, int df) : this(skipInterval, skipInterval, maxSkipLevels, df)
    {
    }

    /// <summary>
    /// Allocates internal skip buffers.
    /// </summary>
    protected virtual void Init()
    {
        skipBuffer = new ByteBuffersDataOutput[numberOfSkipLevels];
        for (int i = 0; i < numberOfSkipLevels; i++)
        {
            skipBuffer[i] = ByteBuffersDataOutput.NewResettableInstance();
        }
    }

    /// <summary>
    /// Creates new buffers or empties the existing ones
    /// </summary>
    protected virtual void ResetSkip()
    {
        if (skipBuffer == null)
        {
            Init();
        }
        else
        {
            for (int i = 0; i < skipBuffer.Length; i++)
            {
                skipBuffer[i].Reset();
            }
        }
    }

    /// <summary>
    /// Subclasses must implement the actual skip data encoding in this method.
    /// </summary>
    /// <param name = "level">the level skip data shall be writing for</param>
    /// <param name = "skipBuffer">the skip buffer to write to</param>
    protected abstract void WriteSkipData(int level, Org.Apache.Lucene.Store.DataOutput skipBuffer);
    /// <summary>
    /// Writes the current skip data to the buffers. The current document frequency determines the max
    /// level is skip data is to be written to.
    /// </summary>
    /// <param name = "df">the current document frequency</param>
    /// <exception cref = "IOException">If an I/O error occurs</exception>
    public virtual void BufferSkip(int df)
    {
        if (!(df % skipInterval == 0))
            Debug.Fail("df%skipInterval==0");
        int numLevels = 1;
        // This optimizes the most common case i.e. numLevels = 1, it does a single modulo check to
        // catch that case
        if (df % windowLength == 0)
        {
            numLevels++;
            df /= windowLength;
            // determine max level
            while ((df % skipMultiplier) == 0 && numLevels < numberOfSkipLevels)
            {
                numLevels++;
                df /= skipMultiplier;
            }
        }

        long childPointer = 0;
        for (int level = 0; level < numLevels; level++)
        {
            WriteSkipData(level, skipBuffer[level]);
            long newChildPointer = skipBuffer[level].Count();
            if (level != 0)
            {
                // store child pointers for all levels except the lowest
                WriteChildPointer(childPointer, skipBuffer[level]);
            }

            // remember the childPointer for the next level
            childPointer = newChildPointer;
        }
    }

    /// <summary>
    /// Writes the buffered skip lists to the given output.
    /// </summary>
    /// <param name = "output">the IndexOutput the skip lists shall be written to</param>
    /// <returns>the pointer the skip list starts</returns>
    public virtual long WriteSkip(Org.Apache.Lucene.Store.IndexOutput output)
    {
        long skipPointer = output.GetFilePointer();
        // System.out.println("skipper.writeSkip fp=" + skipPointer);
        if (skipBuffer == null || skipBuffer.Length == 0)
            return skipPointer;
        for (int level = numberOfSkipLevels - 1; level > 0; level--)
        {
            long length = skipBuffer[level].Count();
            if (length > 0)
            {
                WriteLevelLength(length, output);
                skipBuffer[level].CopyTo(output);
            }
        }

        skipBuffer[0].CopyTo(output);
        return skipPointer;
    }

    /// <summary>
    /// Writes the length of a level to the given output.
    /// </summary>
    /// <param name = "levelLength">the length of a level</param>
    /// <param name = "output">the IndexOutput the length shall be written to</param>
    protected virtual void WriteLevelLength(long levelLength, Org.Apache.Lucene.Store.IndexOutput output)
    {
        output.WriteVLong(levelLength);
    }

    /// <summary>
    /// Writes the child pointer of a block to the given output.
    /// </summary>
    /// <param name = "childPointer">block of higher level point to the lower level</param>
    /// <param name = "skipBuffer">the skip buffer to write to</param>
    protected virtual void WriteChildPointer(long childPointer, Org.Apache.Lucene.Store.DataOutput skipBuffer)
    {
        skipBuffer.WriteVLong(childPointer);
    }
}
