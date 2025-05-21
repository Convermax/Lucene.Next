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

namespace Org.Apache.Lucene.Tests.Util;
public class TestLineFileDocs : LuceneTestCase
{
    /// <summary>
    /// Tests that {@link #expectThrows} behaves correctly when the Runnable throws (an instance of a
    /// subclass of) the expected Exception type: by returning that Exception.
    /// </summary>
    public virtual void TestDateFieldNormalization()
    {
        // europarl corpus uses this data format.
        AssertEquals(LocalDateTime.Of(2023, 2, 23, 0, 0), LineFileDocs.DATE_FIELD_VALUE_TO_LOCALDATETIME.Apply("2023-02-23"));
        // enwiki uses this data format.
        AssertEquals(LocalDateTime.Of(2010, 1, 12, 12, 32, 45), LineFileDocs.DATE_FIELD_VALUE_TO_LOCALDATETIME.Apply("12-JAN-2010 12:32:45.000"));
    }
}