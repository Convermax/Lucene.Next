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

namespace Lucene.Analysis.Hunspell;
public enum TimeoutPolicy
{
    /// <summary>
    /// Let the computation complete even if it takes ages
    /// </summary>
    NO_TIMEOUT,
    /// <summary>
    /// Just stop the calculation and return whatever has been computed so far
    /// </summary>
    RETURN_PARTIAL_RESULT,
    /// <summary>
    /// Throw an exception (e.g. {@link SuggestionTimeoutException}) to make it more clear to the
    /// caller that the timeout happened and the returned results might not be reliable or
    /// reproducible.
    /// </summary>
    THROW_EXCEPTION
}