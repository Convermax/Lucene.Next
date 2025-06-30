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

namespace Lucene.Queries.Payloads;
public interface PayloadMatcher
{
    /// <summary>
    /// This method tests if two BytesRef match.
    /// </summary>
    /// <param name = "source">left side of the compare</param>
    /// <param name = "payload">right side of the compare</param>
    /// <returns>true if the BytesRefs are matching, otherwise false.</returns>
    bool ComparePayload(BytesRef source, BytesRef payload);
}