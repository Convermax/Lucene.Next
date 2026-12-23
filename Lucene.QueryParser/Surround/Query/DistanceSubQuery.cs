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

namespace Lucene.Queryparser.Surround.Query;
public interface DistanceSubQuery
{
    /// <summary>
    /// When distanceSubQueryNotAllowed() returns non null, the reason why the subquery is not allowed
    /// as a distance subquery is returned. <br>
    /// When distanceSubQueryNotAllowed() returns null {@link #addSpanQueries(SpanNearClauseFactory)}
    /// can be used in the creation of the span near clause for the subquery.
    /// </summary>
    string DistanceSubQueryNotAllowed();
    void AddSpanQueries(SpanNearClauseFactory sncf);
}