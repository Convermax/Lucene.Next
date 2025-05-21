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

namespace Org.Apache.Lucene.Store;
public enum ReadAdvice
{
    /// <summary>
    /// Normal behavior. Data is expected to be read mostly sequentially. The system is expected to
    /// cache the hottest pages.
    /// </summary>
    NORMAL,
    /// <summary>
    /// Data is expected to be read in a random-access fashion, either by {@link IndexInput#seek(long)
    /// seeking} often and reading relatively short sequences of bytes at once, or by reading data
    /// through the {@link RandomAccessInput} abstraction in random order.
    /// </summary>
    RANDOM,
    /// <summary>
    /// Data is expected to be read sequentially with very little seeking at most. The system may read
    /// ahead aggressively and free pages soon after they are accessed.
    /// </summary>
    SEQUENTIAL,
    /// <summary>
    /// Data is treated as random-access memory in practice. {@link Directory} implementations may
    /// explicitly load the content of the file in memory, or provide hints to the system so that it
    /// loads the content of the file into the page cache at open time. This should only be used on
    /// very small files that can be expected to fit in RAM with very high confidence.
    /// </summary>
    RANDOM_PRELOAD
}