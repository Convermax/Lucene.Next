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
/// <summary>
/// A hint that a file is not worth keeping in memory. It may be read often; what it lacks is reuse
/// worth caching for, because its reads repeat in no pattern a cache can exploit, or because it is
/// large enough next to the rest of the index that holding it would push out data that does benefit.
///
/// <p>Close to {@link ReadOnceHint}, and weaker: it does not claim the file is read once, or in
/// order, or even that a read never revisits bytes another read has touched.
/// </summary>
public enum NoReuseHint
{
    INSTANCE
}
