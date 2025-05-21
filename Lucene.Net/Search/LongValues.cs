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

namespace Org.Apache.Lucene.Search;
public abstract class LongValues
{
    /// <summary>
    /// Get the long value for the current document
    /// </summary>
    public abstract long LongValue();
    /// <summary>
    /// Advance this instance to the given document id
    /// </summary>
    /// <returns>true if there is a value for this document</returns>
    public abstract bool AdvanceExact(int doc);
}