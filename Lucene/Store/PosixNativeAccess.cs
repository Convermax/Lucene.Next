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
using System.Globalization;
using System.Runtime.InteropServices;

namespace Lucene.Store;

internal sealed class PosixNativeAccess : NativeAccess
{
    private static readonly Logger Log = Logger.GetLogger(typeof(PosixNativeAccess).GetName());
    // these constants were extracted from glibc and macos header files - luckily they are the same:
    /// <summary>
    /// No further special treatment.
    /// </summary>
    public static readonly int PosixMadvNormal = 0;
    /// <summary>
    /// Expect random page references.
    /// </summary>
    public static readonly int PosixMadvRandom = 1;
    /// <summary>
    /// Expect sequential page references.
    /// </summary>
    public static readonly int PosixMadvSequential = 2;
    /// <summary>
    /// Will need these pages.
    /// </summary>
    public static readonly int PosixMadvWillneed = 3;
    /// <summary>
    /// Don't need these pages.
    /// </summary>
    public static readonly int PosixMadvDontneed = 4;
    private static readonly int pageSize;
    private static readonly Optional<NativeAccess> instance;
    private PosixNativeAccess()
    {
    }

    internal static Optional<NativeAccess> GetInstance()
    {
        return instance;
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
                Log.Warning("Cannot initialize native function bindings: " + e.Message);
            }
        }

        pageSize = pagesize;
        PosixNativeAccess.instance = instance is null ? Optional<NativeAccess>.Empty() : Optional<NativeAccess>.Of(instance);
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
        Madvise(segment, PosixMadvWillneed);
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
            throw new IOException(string.Format(CultureInfo.InvariantCulture, "Call to posix_madvise with address=0x{0:X8} and byteSize={1} failed with return code {2}.", segment.Address(), segment.ByteSize(), ret));
        }
    }

    private int MapReadAdvice(ReadAdvice readAdvice)
    {
        return readAdvice switch
        {
            ReadAdvice.Normal => PosixMadvNormal,
            ReadAdvice.Random => PosixMadvRandom,
            ReadAdvice.Sequential => PosixMadvSequential
        };
    }

    public override int GetPageSize()
    {
        return pageSize;
    }
}
