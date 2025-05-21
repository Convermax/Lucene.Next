using Org.Apache.Lucene.Analysis;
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

namespace Org.Apache.Lucene.Analysis.Tokenattributes;
public interface FlagsAttribute : Org.Apache.Lucene.Util.Attribute
{
    /// <summary>
    /// Get the bitset for any bits that have been set.
    /// </summary>
    /// <returns>The bits</returns>
    /// <remarks>@see#getFlags()</remarks>
    int GetFlags();
    /// <summary>
    /// Set the flags to a new bitset.
    /// </summary>
    /// <remarks>@see#getFlags()</remarks>
    void SetFlags(int flags);
}