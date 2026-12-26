using Lucene.Tests.Util;

namespace Lucene.Search.Grouping;

public class TestTopGroups : LuceneTestCase
{
    public virtual void TestAllGroupsEmptyInSecondPass()
    {
        NarrativeMergeTestImplementation(false, false, false, false);
    }

    public virtual void TestSomeGroupsEmptyInSecondPass()
    {
        NarrativeMergeTestImplementation(false, false, false, true);
        NarrativeMergeTestImplementation(false, false, true, false);
        NarrativeMergeTestImplementation(false, false, true, true);

        NarrativeMergeTestImplementation(false, true, false, false);
        NarrativeMergeTestImplementation(false, true, false, true);
        NarrativeMergeTestImplementation(false, true, true, false);
        NarrativeMergeTestImplementation(false, true, true, true);

        NarrativeMergeTestImplementation(true, false, false, false);
        NarrativeMergeTestImplementation(true, false, false, true);
        NarrativeMergeTestImplementation(true, false, true, false);
        NarrativeMergeTestImplementation(true, false, true, true);

        NarrativeMergeTestImplementation(true, true, false, false);
        NarrativeMergeTestImplementation(true, true, false, true);
        NarrativeMergeTestImplementation(true, true, true, false);
    }

    public virtual void TestNoGroupsEmptyInSecondPass()
    {
        NarrativeMergeTestImplementation(true, true, true, true);
    }

    /*
    * This method implements tests for the <code>TopGroup.merge</code> method
    * using a narrative approach. Use of a creative narrative may seem unusual
    * or even silly but the idea behind it is to make it hopefully easier to
    * reason about the documents and groups and scores in the test whilst testing
    * several scenario permutations.
    *
    * Imagine:
    *
    * Each document represents (say) a picture book of an animal.
    * We are searching for two books and wish to draw a picture of our own, inspired by the books.
    * We think that large animals are easier to draw and therefore order the books by the featured animal's size.
    * We think that different colors would make for a good drawing and therefore group the books by the featured animal's color.
    *
    * Index content:
    *
    * The documents are in 2 groups ("blue" and "red") and there are 4 documents across 2 shards:
    * shard 1 (blue whale, red ant) and shard 2 (blue dragonfly, red squirrel).
    *
    * If all documents are present the "blue whale" and the "red squirrel" documents would be returned
    * for our drawing since they are the largest animals in their respective groups.
    *
    * Test permutations (haveBlueWhale, haveRedAnt, haveBlueDragonfly, haveRedSquirrel) arise because
    * in the first pass of the search all documents can be present, but
    * in the second pass of the search some documents could be missing
    * if they have been deleted 'just so' between the two phases.
    *
    * Additionally a <code>haveAnimal == false</code> condition also represents scenarios where a given
    * group has documents on some but not all shards in the collection.
    */
    private void NarrativeMergeTestImplementation(bool haveBlueWhale, bool haveRedAnt, bool haveBlueDragonfly, bool haveRedSquirrel)
    {
        string blueGroupValue = "blue";
        string redGroupValue = "red";
        int? redAntSize = 1;
        int? blueDragonflySize = 10;
        int? redSquirrelSize = 100;
        int? blueWhaleSize = 1000;
        float redAntScore = redAntSize.Value;
        float blueDragonflyScore = blueDragonflySize.Value;
        float redSquirrelScore = redSquirrelSize.Value;
        float blueWhaleScore = blueWhaleSize.Value;
        Sort sort = Sort.Relevance;
        TopGroups<string> shard1TopGroups;
        {
            GroupDocs<string> group1 = haveBlueWhale ? CreateSingletonGroupDocs(blueGroupValue, new object[] { blueWhaleSize }, 1 /* docId */ , blueWhaleScore, 0 /* shardIndex */ ) : CreateEmptyGroupDocs(blueGroupValue, new object[] { blueWhaleSize });
            GroupDocs<string> group2 = haveRedAnt ? CreateSingletonGroupDocs(redGroupValue, new object[] { redAntSize }, 2 /* docId */ , redAntScore, 0 /* shardIndex */ ) : CreateEmptyGroupDocs(redGroupValue, new object[] { redAntSize });

            shard1TopGroups = new TopGroups<string>(sort.GetSort() /* groupSort */ , sort.GetSort() /* withinGroupSort */ , group1.ScoreDocs.Length + group2.ScoreDocs.Length /* totalHitCount */ , group1.ScoreDocs.Length + group2.ScoreDocs.Length /* totalGroupedHitCount */ , CombineGroupDocs(group1, group2) /* groups */ , (haveBlueWhale ? blueWhaleScore : (haveRedAnt ? redAntScore : float.NaN)) /* maxScore */ );
        }

        TopGroups<string> shard2TopGroups;
        {
            GroupDocs<string> group1 = haveBlueDragonfly ? CreateSingletonGroupDocs(blueGroupValue, new object[] { blueDragonflySize }, 3 /* docId */ , blueDragonflyScore, 1 /* shardIndex */ ) : CreateEmptyGroupDocs(blueGroupValue, new object[] { blueDragonflySize });
            GroupDocs<string> group2 = haveRedSquirrel ? CreateSingletonGroupDocs(redGroupValue, new object[] { redSquirrelSize }, 4 /* docId */ , redSquirrelScore, 1 /* shardIndex */ ) : CreateEmptyGroupDocs(redGroupValue, new object[] { redSquirrelSize });

            shard2TopGroups = new TopGroups<string>(sort.GetSort() /* groupSort */ , sort.GetSort() /* withinGroupSort */ , group1.ScoreDocs.Length + group2.ScoreDocs.Length /* totalHitCount */ , group1.ScoreDocs.Length + group2.ScoreDocs.Length /* totalGroupedHitCount */ , CombineGroupDocs(group1, group2) /* groups */ , (haveRedSquirrel ? redSquirrelScore : (haveBlueDragonfly ? blueDragonflyScore : float.NaN)) /* maxScore */ );
        }

        TopGroups<string> mergedTopGroups = TopGroups<string>.Merge(ListUtils.Of(shard1TopGroups, shard2TopGroups), sort /* groupSort */ , sort /* docSort */ , 0 /* docOffset */ , 2 /* docTopN */ , TopGroups<string>.ScoreMergeMode.None);
        AssertNotNull(mergedTopGroups);
        int expectedCount = (haveBlueWhale ? 1 : 0) + (haveRedAnt ? 1 : 0) + (haveBlueDragonfly ? 1 : 0) + (haveRedSquirrel ? 1 : 0);

        AssertEquals(expectedCount, mergedTopGroups.TotalHitCount);
        AssertEquals(expectedCount, mergedTopGroups.TotalGroupedHitCount);

        AssertEquals(2, mergedTopGroups.Groups.Length);
        {
            AssertEquals(blueGroupValue, mergedTopGroups.Groups[0].GroupValue);
            float expectedBlueMaxScore = (haveBlueWhale ? blueWhaleScore : (haveBlueDragonfly ? blueDragonflyScore : float.NaN));
            CheckMaxScore(expectedBlueMaxScore, mergedTopGroups.Groups[0].MaxScore);
        }

        {
            AssertEquals(redGroupValue, mergedTopGroups.Groups[1].GroupValue);
            float expectedRedMaxScore = (haveRedSquirrel ? redSquirrelScore : (haveRedAnt ? redAntScore : float.NaN));
            CheckMaxScore(expectedRedMaxScore, mergedTopGroups.Groups[1].MaxScore);
        }

        float expectedMaxScore = (haveBlueWhale ? blueWhaleScore : (haveRedSquirrel ? redSquirrelScore : (haveBlueDragonfly ? blueDragonflyScore : (haveRedAnt ? redAntScore : float.NaN))));
        CheckMaxScore(expectedMaxScore, mergedTopGroups.MaxScore);
    }

    private static void CheckMaxScore(float expected, float actual)
    {
        if (float.IsNaN(expected))
        {
            AssertTrue(float.IsNaN(actual));
        }
        else
        {
            AssertEquals(expected, actual, 0.0);
        }
    }

    // helper methods
    private static GroupDocs<string> CreateEmptyGroupDocs(string groupValue, object[] groupSortValues)
    {
        return new GroupDocs<string>(float.NaN /* score */ , float.NaN /* maxScore */ , new TotalHits(0, TotalHitsRelation.EqualTo), new ScoreDoc[0], groupValue, groupSortValues);
    }

    private static GroupDocs<string> CreateSingletonGroupDocs(string groupValue, object[] groupSortValues, int docId, float docScore, int shardIndex)
    {
        return new GroupDocs<string>(float.NaN /* score */ , docScore /* maxScore */ , new TotalHits(1, TotalHitsRelation.EqualTo), new ScoreDoc[] { new ScoreDoc(docId, docScore, shardIndex) }, groupValue, groupSortValues);
    }

    private static GroupDocs<string>[] CombineGroupDocs(GroupDocs<string> group0, GroupDocs<string> group1)
    {
        GroupDocs<string>[] groups = new GroupDocs<string>[2];
        groups[0] = group0;
        groups[1] = group1;
        return groups;
    }
}
