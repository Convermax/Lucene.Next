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

namespace Lucene.Util.Hnsw;
public interface CloseableRandomVectorScorerSupplier : IDisposable, RandomVectorScorerSupplier
{
    int TotalVectorCount();
    static CloseableRandomVectorScorerSupplier Create(RandomVectorScorerSupplier supplier, int totalVectorCount, IDisposable onClose)
    {
        return new AnonymousCloseableRandomVectorScorerSupplier();
    }
}