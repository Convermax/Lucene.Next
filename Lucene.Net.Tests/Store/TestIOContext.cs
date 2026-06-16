using static Lucene.Store.IOContext;
using Lucene.Tests.Util;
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
public class TestIOContext : LuceneTestCase
{
    internal static readonly Type UOE = typeof(NotSupportedException);
    public virtual void TestUnmodifiable()
    {
        foreach (var context in GetContexts())
        {
            ExpectThrows(UOE, (() => context.Hints().Remove(RandomHint())));
            ExpectThrows(UOE, (() => context.Hints().RemoveAll(List.Of(RandomHint()))));
            ExpectThrows(UOE, (() => context.Hints().Add(RandomHint())));
            var prevHints = context.Hints();
            var newHint = RandomHint();
            var newContext = context.WithHints(newHint);
            AssertEquals(prevHints, context.Hints());
            AssertEquals(context.Context(), newContext.Context());
            AssertEquals(context.MergeInfo(), newContext.MergeInfo());
            AssertEquals(context.FlushInfo(), newContext.FlushInfo());
            if (context != newContext)
            {
                AssertTrue(context.MergeInfo() == null && context.FlushInfo() == null);
                AssertEquals(Set.Of(newHint), newContext.Hints());
            }
            else
            {
                AssertTrue(context.MergeInfo() != null || context.FlushInfo() != null);
            }
        }
    }

    protected virtual IList<Lucene.Store.IOContext> GetContexts()
    {
        return List.Of(IOContext.DEFAULT, IOContext.READONCE, IOContext.Flush(new FlushInfo(1, 2)), IOContext.Merge(new MergeInfo(1, 2, true, 4)));
    }

    internal static FileOpenHint RandomHint()
    {
        var values = Random().NextInt(5) switch
        {
            0 => DataAccessHint.Values(),
            1 => FileDataHint.Values(),
            2 => FileTypeHint.Values(),
            3 => PreloadHint.Values(),
            4 => CustomTestHint.Values(),
            _ => new InvalidOperationException("Unexpected value")};
        return values[Random().NextInt(values.length)];
    }

    internal enum CustomTestHint
    {
        CUSTOM_TEST_HINT1,
        CUSTOM_TEST_HINT2
    }
}