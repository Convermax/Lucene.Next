using Lucene.Util;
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

namespace Lucene.Store;
public interface RandomAccessInput
{
    /// <summary>
    /// The number of bytes in the file.
    /// </summary>
    long Length();
    /// <summary>
    /// Reads a byte at the given position in the file
    /// </summary>
    /// <remarks>@seeDataInput#readByte</remarks>
    byte ReadByte(long pos);
    /// <summary>
    /// Reads a specified number of bytes starting at a given position into an array at the specified
    /// offset.
    /// </summary>
    /// <remarks>@seeDataInput#readBytes</remarks>
    void ReadBytes(long pos, byte[] bytes, int offset, int length)
    {
        for (int i = 0; i < length; i++)
        {
            bytes[offset + i] = ReadByte(pos + i);
        }
    }

    /// <summary>
    /// Reads a short (LE byte order) at the given position in the file
    /// </summary>
    /// <remarks>
    /// @seeDataInput#readShort
    /// @seeBitUtil#VH_LE_SHORT
    /// </remarks>
    short ReadShort(long pos);
    /// <summary>
    /// Reads an integer (LE byte order) at the given position in the file
    /// </summary>
    /// <remarks>
    /// @seeDataInput#readInt
    /// @seeBitUtil#VH_LE_INT
    /// </remarks>
    int ReadInt(long pos);
    /// <summary>
    /// Reads a long (LE byte order) at the given position in the file
    /// </summary>
    /// <remarks>
    /// @seeDataInput#readLong
    /// @seeBitUtil#VH_LE_LONG
    /// </remarks>
    long ReadLong(long pos);
    /// <summary>
    /// Prefetch data in the background.
    /// </summary>
    /// <remarks>@seeIndexInput#prefetch</remarks>
    bool Prefetch(long offset, long length)
    {
        return false;
    }

    /// <summary>
    /// Returns a hint whether all the contents of this input are resident in physical memory.
    /// </summary>
    /// <remarks>@seeIndexInput#isLoaded()</remarks>
    Optional<bool> IsLoaded()
    {
        return Optional<bool>.Empty();
    }
}