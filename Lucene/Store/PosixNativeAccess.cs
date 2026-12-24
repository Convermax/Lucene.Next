/*
 * Licensed to the Apache Software Foundation (ASF) under one or more
 * contributor license agreements.  See the NOTICE file distributed with
 * this work for additional information regarding copyright ownership.
 * The ASF licenses this file to You under the Apache License, Version 2.0
 * (the "License"); you may not use this file except in compliance with
 * the License.  You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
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
using System.Globalization;
using System.Runtime.InteropServices;

namespace Lucene.Store;

internal sealed class PosixNativeAccess : NativeAccess
{
    private static readonly Logger LOG = Logger.GetLogger(typeof(PosixNativeAccess).GetName());
    // these constants were extracted from glibc and macos header files - luckily they are the same:
    /// <summary>
    /// No further special treatment.
    /// </summary>
    public static readonly int POSIX_MADV_NORMAL = 0;
    /// <summary>
    /// Expect random page references.
    /// </summary>
    public static readonly int POSIX_MADV_RANDOM = 1;
    /// <summary>
    /// Expect sequential page references.
    /// </summary>
    public static readonly int POSIX_MADV_SEQUENTIAL = 2;
    /// <summary>
    /// Will need these pages.
    /// </summary>
    public static readonly int POSIX_MADV_WILLNEED = 3;
    /// <summary>
    /// Don't need these pages.
    /// </summary>
    public static readonly int POSIX_MADV_DONTNEED = 4;
    private static readonly int PAGE_SIZE;
    private static readonly Optional<NativeAccess> INSTANCE;
    private PosixNativeAccess()
    {
    }

    internal static Optional<NativeAccess> GetInstance()
    {
        return INSTANCE;
    }

    static PosixNativeAccess()
    {
        int pagesize = -1;
        PosixNativeAccess instance = null;
        if (IntPtr.Size == sizeof(long))
        {
            // we only support 64 bits at the moment
            try
            {
                pagesize = getpagesize();
                instance = new PosixNativeAccess();
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
            {
                LOG.Warning("Cannot initialize native function bindings: " + e.Message);
            }
        }

        PAGE_SIZE = pagesize;
        INSTANCE = instance is null ? Optional<NativeAccess>.Empty() : Optional<NativeAccess>.Of(instance);
    }

    [DllImport("libc")]
    private static extern int posix_madvise(nint address, nint length, int advice);

    [DllImport("libc")]
    private static extern int getpagesize();

    public override void Madvise(MemorySegment segment, ReadAdvice readAdvice)
    {
        int advice = MapReadAdvice(readAdvice);
        Madvise(segment, advice);
    }

    public override void MadviseWillNeed(MemorySegment segment)
    {
        Madvise(segment, POSIX_MADV_WILLNEED);
    }

    private void Madvise(MemorySegment segment, int advice)
    {
        // Note: madvise is bypassed if the segment should be preloaded via MemorySegment#load.
        if (segment.ByteSize() == 0L)
        {
            return; // empty segments should be excluded, because they may have no address at all
        }

        int ret = posix_madvise((nint)segment.Address(), (nint)segment.ByteSize(), advice);
        if (ret != 0)
        {
            throw new System.IO.IOException(string.Format(CultureInfo.InvariantCulture, "Call to posix_madvise with address=0x{0:X8} and byteSize={1} failed with return code {2}.", segment.Address(), segment.ByteSize(), ret));
        }
    }

    private int MapReadAdvice(ReadAdvice readAdvice)
    {
        return readAdvice switch
        {
            ReadAdvice.NORMAL => POSIX_MADV_NORMAL,
            ReadAdvice.RANDOM => POSIX_MADV_RANDOM,
            ReadAdvice.SEQUENTIAL => POSIX_MADV_SEQUENTIAL
        };
    }

    public override int GetPageSize()
    {
        return PAGE_SIZE;
    }
}
