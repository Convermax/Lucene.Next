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
public enum Pruning
{
    /// <summary>
    /// Not allowed to skip documents.
    /// </summary>
    NONE,
    /// <summary>
    /// Allowed to skip documents that compare strictly better than the top value, or strictly worse
    /// than the bottom value.
    /// </summary>
    GREATER_THAN,
    /// <summary>
    /// Allowed to skip documents that compare better than the top value, or worse than or equal to the
    /// bottom value.
    /// </summary>
    GREATER_THAN_OR_EQUAL_TO
}