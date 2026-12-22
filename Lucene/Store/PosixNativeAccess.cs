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
    private static readonly MethodHandle MHposix_madvise;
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
        MethodHandle adviseHandle = null;
        int pagesize = -1;
        PosixNativeAccess instance = null;
        if (ValueLayout.ADDRESS.ByteSize() == Long.BYTES)
        {

            // we only support 64 bits at the moment
            try
            {
                Linker linker = Linker.NativeLinker();
                SymbolLookup stdlib = linker.DefaultLookup();
                adviseHandle = LookupMadvise(linker, stdlib);
                pagesize = (int)(LookupGetPageSize(linker, stdlib).InvokeExact());
                instance = new PosixNativeAccess();
            }
            catch (NotSupportedException uoe)
            {
                LOG.Warning("Cannot initialize native function bindings: " + uoe.GetMessage());
            }
            catch (IllegalCallerException _)
            {
                LOG.Warning(String.Format(Locale.ENGLISH, "Lucene has no access to native functions. To enable access to native functions, " + "pass the following on command line: --enable-native-access={0}", Optional.OfNullable(typeof(PosixNativeAccess).GetModule().GetName()).OrElse("ALL-UNNAMED")));
            }
            catch (Exception re)
            {
                LOG.Warning("Cannot initialize native function bindings (linker is incompatible): " + re.ToString());
            }
            catch (Exception e)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(e);
            }
        }

        MHposix_madvise = adviseHandle;
        PAGE_SIZE = pagesize;
        INSTANCE = Optional.OfNullable(instance);
    }

    private static MethodHandle LookupMadvise(Linker linker, SymbolLookup stdlib)
    {
        return FindFunction(linker, stdlib, "posix_madvise", FunctionDescriptor.Of(ValueLayout.JAVA_INT, ValueLayout.ADDRESS, ValueLayout.JAVA_LONG, ValueLayout.JAVA_INT));
    }

    private static MethodHandle LookupGetPageSize(Linker linker, SymbolLookup stdlib)
    {
        return FindFunction(linker, stdlib, "getpagesize", FunctionDescriptor.Of(ValueLayout.JAVA_INT));
    }

    private static MethodHandle FindFunction(Linker linker, SymbolLookup lookup, string name, FunctionDescriptor desc)
    {
        MemorySegment symbol = lookup.Find(name).OrElseThrow((() => new NotSupportedException("Platform has no symbol for '" + name + "' in libc.")));
        return linker.DowncallHandle(symbol, desc);
    }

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

            // empty segments should be excluded, because they may have no address at all
            return;
        }

        int ret;
        try
        {
            ret = (int)(MHposix_madvise.InvokeExact(segment, segment.ByteSize(), advice));
        }
        catch (Exception th)
        {
            throw new InvalidOperationException(th);
        }

        if (ret != 0)
        {
            throw new System.IO.IOException(String.Format(Locale.ENGLISH, "Call to posix_madvise with address=0x{0:X8} and byteSize={1} failed with return code {2}.", segment.Address(), segment.ByteSize(), ret));
        }
    }

    private int MapReadAdvice(ReadAdvice readAdvice)
    {
        return readAdvice switch
        {
            NORMAL => POSIX_MADV_NORMAL,
            RANDOM => POSIX_MADV_RANDOM,
            SEQUENTIAL => POSIX_MADV_SEQUENTIAL
        };
    }

    public override int GetPageSize()
    {
        return PAGE_SIZE;
    }
}
