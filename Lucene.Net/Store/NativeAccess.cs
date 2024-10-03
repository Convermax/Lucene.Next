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
internal abstract class NativeAccess
{
    /// <summary>
    /// Invoke the {@code madvise} call for the given {@link MemorySegment}.
    /// </summary>
    public abstract void Madvise(MemorySegment segment, ReadAdvice readAdvice);
    /// <summary>
    /// Invoke the {@code madvise} call for the given {@link MemorySegment} with {@code MADV_WILLNEED}.
    /// </summary>
    public abstract void MadviseWillNeed(MemorySegment segment);
    /// <summary>
    /// Returns native page size.
    /// </summary>
    public abstract int GetPageSize();
    /// <summary>
    /// Return the NativeAccess instance for this platform. At the moment we only support Linux and
    /// MacOS.
    /// </summary>
    public static Optional<NativeAccess> GetImplementation()
    {
        if (Constants.LINUX || Constants.MAC_OS_X)
        {
            throw new NotImplementedException();
            //return PosixNativeAccess.GetInstance();
        }

        return Optional<NativeAccess>.Empty();
    }
}