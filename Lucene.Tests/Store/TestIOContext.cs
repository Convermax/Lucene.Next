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

using static System.MatcherAssert.Matchers;
using static System.MatcherAssert;

namespace Lucene.Store;
public class TestIOContext : LuceneTestCase
{
    internal static readonly Type UOE = typeof(NotSupportedException);
    public virtual void TestUnmodifiable()
    {
        foreach (var context in GetContexts())
        {
            ExpectThrows(UOE, (() => context.Hints().Remove(RandomHint())));
            ExpectThrows(UOE, (() => context.Hints().RemoveAll(ListUtils.Of(RandomHint()))));
            ExpectThrows(UOE, (() => context.Hints().Add(RandomHint())));
            var prevHints = context.Hints();
            var newHint = RandomHint();
            var newContext = context.WithHints(newHint);
            AssertEquals(prevHints, context.Hints());
            AssertEquals(context.DoContext(), newContext.DoContext());
            AssertEquals(context.MergeInfo(), newContext.MergeInfo());
            AssertEquals(context.FlushInfo(), newContext.FlushInfo());
            AssertEquals(Set.Of(newHint), newContext.Hints());
        }
    }

    /// <summary>
    /// Every context rejects two hints of one type, since a hint is looked up by its type.
    /// </summary>
    public virtual void TestRejectsRepeatedHintType()
    {
        foreach (var context in GetContexts())
        {
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => context.WithHints(DataAccessHint.RANDOM, DataAccessHint.SEQUENTIAL));
        }
    }

    /// <summary>
    /// A merge context with no MergeInfo, which is all a reader reopening a file can say.
    /// </summary>
    public virtual void TestMergeWithoutMergeInfo()
    {
        IOContext context = IOContext.Merge();
        AssertEquals(IOContext.Context.MERGE, context.DoContext());
        AssertNull(context.MergeInfo());
        AssertNull(context.FlushInfo());
        AssertEquals(Set.Of<object>(), context.Hints());

        IOContext withHint = context.WithHints(DataAccessHint.SEQUENTIAL);
        AssertEquals(IOContext.Context.MERGE, withHint.DoContext());
        AssertNull(withHint.MergeInfo());
        AssertEquals(Set.Of<object>(DataAccessHint.SEQUENTIAL), withHint.Hints());
    }

    public virtual void TestHintsOfClass()
    {
        IOContext context = IOContext.DEFAULT.WithHints(CustomTestHint.CUSTOM_TEST_HINT1, PreloadHint.INSTANCE, DataAccessHint.SEQUENTIAL);
        AssertThat(context.Hints<CustomTestHint>(typeof(CustomTestHint)).ToArray(), ArrayContainingInAnyOrder(CustomTestHint.CUSTOM_TEST_HINT1));
    }

    public virtual void TestRemoveHint()
    {
        IOContext context = IOContext.DEFAULT.WithHints(CustomTestHint.CUSTOM_TEST_HINT1, PreloadHint.INSTANCE, DataAccessHint.SEQUENTIAL);
        AssertThat(context.RemoveHints(typeof(CustomTestHint)).ToArray(), ArrayContainingInAnyOrder<object>(PreloadHint.INSTANCE, DataAccessHint.SEQUENTIAL));
        AssertThat(context.RemoveHints(typeof(DataAccessHint)).ToArray(), ArrayContainingInAnyOrder<object>(CustomTestHint.CUSTOM_TEST_HINT1, PreloadHint.INSTANCE));
    }

    public virtual void TestOverrideHints()
    {
        IOContext context = IOContext.READONCE.OverrideHints(DataAccessHint.RANDOM, FileTypeHint.INDEX);
        AssertThat(context.Hints(), ContainsInAnyOrder<object>(DataAccessHint.RANDOM, FileTypeHint.INDEX, ReadOnceHint.INSTANCE));
        AssertEquals(IOContext.READONCE.DoContext(), context.DoContext());

        IOContext replaced = context.OverrideHints(FileTypeHint.DATA);
        AssertThat(replaced.Hints(), ContainsInAnyOrder<object>(DataAccessHint.RANDOM, FileTypeHint.DATA, ReadOnceHint.INSTANCE));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => IOContext.DEFAULT.OverrideHints(DataAccessHint.RANDOM, DataAccessHint.SEQUENTIAL));
    }

    protected virtual IList<Lucene.Store.IOContext> GetContexts()
    {
        return ListUtils.Of(IOContext.DEFAULT, IOContext.READONCE, IOContext.Flush(new FlushInfo(1, 2)), IOContext.Merge(), IOContext.Merge(new MergeInfo(1, 2, true, 4)));
    }

    internal static object RandomHint()
    {
        Array values = Random().NextInt(5) switch
        {
            0 => Enum.GetValues<DataAccessHint>(),
            1 => Enum.GetValues<FileDataHint>(),
            2 => Enum.GetValues<FileTypeHint>(),
            3 => Enum.GetValues<PreloadHint>(),
            4 => Enum.GetValues<CustomTestHint>(),
            _ => throw new InvalidOperationException("Unexpected value")};
        return values.GetValue(Random().NextInt(values.Length));
    }

    internal enum CustomTestHint
    {
        CUSTOM_TEST_HINT1,
        CUSTOM_TEST_HINT2
    }
}