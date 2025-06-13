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
public class SuggestionTimeoutException : Exception
{
    private readonly IList<string> partialResult;
    public SuggestionTimeoutException(string message, IList<string> partialResult) : base(message)
    {
        this.partialResult = partialResult == null ? null : Collections.UnmodifiableList(partialResult);
    }

    /// <summary>
    /// </summary>
    /// <returns>partial result calculated by {@link Hunspell#suggest} before the time limit was
    ///     exceeded, or {@code null} if there's none available</returns>
    public virtual IList<string> GetPartialResult()
    {
        return partialResult;
    }
}