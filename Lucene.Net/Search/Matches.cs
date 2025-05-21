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
public interface Matches : IEnumerable<string>
{
    /// <summary>
    /// Returns a {@link MatchesIterator} over the matches for a single field, or {@code null} if there
    /// are no matches in that field.
    /// </summary>
    MatchesIterator GetMatches(string field);
    /// <summary>
    /// Returns a collection of Matches that make up this instance; if it is not a composite, then this
    /// returns an empty list
    /// </summary>
    Collection<Matches> GetSubMatches();
}