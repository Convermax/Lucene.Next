using Lucene.Tests.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Store;

public class TestIOContext : LuceneTestCase
{
    internal static readonly Type Uoe = typeof(NotSupportedException);
    public virtual void TestUnmodifiable()
    {
        foreach (var context in GetContexts())
        {
            ExpectThrows(Uoe, () => context.Hints().Remove(RandomHint()));
            ExpectThrows(Uoe, () => context.Hints().RemoveAll(ListUtils.Of(RandomHint())));
            ExpectThrows(Uoe, () => context.Hints().Add(RandomHint()));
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
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => context.WithHints(DataAccessHint.Random, DataAccessHint.Sequential));
        }
    }

    /// <summary>
    /// A merge context with no MergeInfo, which is all a reader reopening a file can say.
    /// </summary>
    public virtual void TestMergeWithoutMergeInfo()
    {
        IOContext context = IOContext.Merge();
        AssertEquals(UsageContext.Merge, context.DoContext());
        AssertNull(context.MergeInfo());
        AssertNull(context.FlushInfo());
        AssertEquals(Set.Of<object>(), context.Hints());

        IOContext withHint = context.WithHints(DataAccessHint.Sequential);
        AssertEquals(UsageContext.Merge, withHint.DoContext());
        AssertNull(withHint.MergeInfo());
        AssertEquals(Set.Of<object>(DataAccessHint.Sequential), withHint.Hints());
    }

    public virtual void TestHintsOfClass()
    {
        IOContext context = IOContext.Default.WithHints(CustomTestHint.CustomTestHint1, PreloadHint.Instance, DataAccessHint.Sequential);
        AssertThat(context.Hints<CustomTestHint>(typeof(CustomTestHint)).ToArray(), ArrayContainingInAnyOrder(CustomTestHint.CustomTestHint1));
    }

    public virtual void TestRemoveHint()
    {
        IOContext context = IOContext.Default.WithHints(CustomTestHint.CustomTestHint1, PreloadHint.Instance, DataAccessHint.Sequential);
        AssertThat(context.RemoveHints(typeof(CustomTestHint)).ToArray(), ArrayContainingInAnyOrder<object>(PreloadHint.Instance, DataAccessHint.Sequential));
        AssertThat(context.RemoveHints(typeof(DataAccessHint)).ToArray(), ArrayContainingInAnyOrder<object>(CustomTestHint.CustomTestHint1, PreloadHint.Instance));
    }

    public virtual void TestOverrideHints()
    {
        IOContext context = IOContext.Readonce.OverrideHints(DataAccessHint.Random, FileTypeHint.Index);
        AssertThat(context.Hints(), ContainsInAnyOrder<object>(DataAccessHint.Random, FileTypeHint.Index, ReadOnceHint.Instance));
        AssertEquals(IOContext.Readonce.DoContext(), context.DoContext());

        IOContext replaced = context.OverrideHints(FileTypeHint.Data);
        AssertThat(replaced.Hints(), ContainsInAnyOrder<object>(DataAccessHint.Random, FileTypeHint.Data, ReadOnceHint.Instance));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => IOContext.Default.OverrideHints(DataAccessHint.Random, DataAccessHint.Sequential));
    }

    protected virtual IList<IOContext> GetContexts()
    {
        return ListUtils.Of(IOContext.Default, IOContext.Readonce, IOContext.Flush(new FlushInfo(1, 2)), IOContext.Merge(), IOContext.Merge(new MergeInfo(1, 2, true, 4)));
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
            _ => throw new InvalidOperationException("Unexpected value")
        };
        return values.GetValue(Random().NextInt(values.Length));
    }

    internal enum CustomTestHint
    {
        CustomTestHint1,
        CustomTestHint2
    }
}
