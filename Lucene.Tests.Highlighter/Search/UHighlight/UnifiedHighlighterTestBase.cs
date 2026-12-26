using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Parent class for unified highlighter tests.
/// </summary>
public abstract class UnifiedHighlighterTestBase : LuceneTestCase
{
    /// <summary>
    /// Randomized field type for the "body" field, generally.
    /// </summary>
    protected readonly FieldType fieldType;

    protected MockAnalyzer indexAnalyzer;
    protected Directory dir;

    internal static readonly FieldType postingsType = new FieldType(TextField.TypeStored);
    internal static readonly FieldType tvType = new FieldType(TextField.TypeStored);
    internal static readonly FieldType postingsWithTvType = new FieldType(TextField.TypeStored);
    internal static readonly FieldType reanalysisType = TextField.TypeStored;

    static UnifiedHighlighterTestBase()
    {
        postingsType.IndexOptions = IndexOptions.DocsAndFreqsAndPositionsAndOffsets;
        postingsType.Freeze();

        tvType.StoreTermVectors = true;
        tvType.StoreTermVectorPositions = true;
        tvType.StoreTermVectorOffsets = true;
        tvType.Freeze();

        postingsWithTvType.IndexOptions = IndexOptions.DocsAndFreqsAndPositionsAndOffsets;
        postingsWithTvType.StoreTermVectors = true;
        postingsWithTvType.Freeze();

        // re-analysis type needs no further changes.
    }

    protected UnifiedHighlighterTestBase(FieldType fieldType)
    {
        this.fieldType = fieldType;
    }

    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        indexAnalyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true);
    }

    public override void TearDown()
    {
        IOUtils.Dispose(dir);
        base.TearDown();
    }

    /// <returns>Returns a <see cref="RandomIndexWriter"/> but avoids using random merge policy, which may
    ///     reorder documents (which assertions rely on).</returns>
    internal static RandomIndexWriter NewIndexOrderPreservingWriter(Directory dir, Analyzer indexAnalyzer)
    {
        IndexWriterConfig iwc = LuceneTestCase.NewIndexWriterConfig(indexAnalyzer);
        iwc.MergePolicy = LuceneTestCase.NewMergePolicy(Random(), false);
        return new RandomIndexWriter(Random(), dir, iwc);
    }

    /// <returns>Returns a <see cref="RandomIndexWriter"/> but avoids using random merge policy, which may
    ///     reorder documents (which assertions rely on).</returns>
    internal virtual RandomIndexWriter NewIndexOrderPreservingWriter()
    {
        return NewIndexOrderPreservingWriter(dir, indexAnalyzer);
    }

    public static FieldType RandomFieldType(Random random, params FieldType[] typePossibilities)
    {
        if (typePossibilities == null || typePossibilities.Length == 0)
        {
            typePossibilities = new FieldType[] { postingsType, tvType, postingsWithTvType, reanalysisType };
        }

        return typePossibilities[random.NextInt(typePossibilities.Length)];
    }

    /// <summary>
    /// for <see cref="com.carrotsearch.randomizedtesting.annotations.ParametersFactory"/>
    /// </summary>
    // https://github.com/carrotsearch/randomizedtesting/blob/master/examples/maven/src/main/java/com/carrotsearch/examples/randomizedrunner/Test007ParameterizedTests.java
    internal static IEnumerable<object[]> ParametersFactoryList()
    {
        return Arrays.AsList(new object[][] { new object[] { postingsType }, new object[] { tvType }, new object[] { postingsWithTvType }, new object[] { reanalysisType } });
    }
}
