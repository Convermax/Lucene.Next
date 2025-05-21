using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Internal.Tests;
public interface IndexPackageAccess
{
    IndexReader.CacheKey NewCacheKey();
    void SetIndexWriterMaxDocs(int limit);
    FieldInfosBuilder NewFieldInfosBuilder(string softDeletesFieldName, string parentFieldName);
    void CheckImpacts(Impacts impacts, int max);
    /// <summary>
    /// Public type exposing {@link FieldInfo} internal builders.
    /// </summary>
    public interface FieldInfosBuilder
    {
        FieldInfosBuilder Add(FieldInfo fi);
        FieldInfos Finish();
    }
}