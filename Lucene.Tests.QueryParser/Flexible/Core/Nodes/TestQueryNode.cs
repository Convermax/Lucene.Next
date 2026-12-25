using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public class TestQueryNode : LuceneTestCase
{
    /* LUCENE-2227 bug in QueryNodeImpl.add() */
    public virtual void TestAddChildren()
    {
        IQueryNode nodeA = new FieldQueryNode(CharBuffer.Wrap("foo"), CharBuffer.Wrap("A"), 0, 1);
        IQueryNode nodeB = new FieldQueryNode(CharBuffer.Wrap("foo"), CharBuffer.Wrap("B"), 1, 2);
        BooleanQueryNode bq = new BooleanQueryNode(Arrays.AsList(nodeA));
        bq.Add(Arrays.AsList(nodeB));
        AssertEquals(2, bq.GetChildren().Count);
    }

    /* LUCENE-3045 bug in QueryNodeImpl.containsTag(String key)*/
    public virtual void TestTags()
    {
        IQueryNode node = new FieldQueryNode(CharBuffer.Wrap("foo"), CharBuffer.Wrap("A"), 0, 1);
        node.SetTag("TaG", new object());
        AssertTrue(node.TagMap.Count > 0);
        AssertTrue(node.ContainsTag("tAg"));
        AssertTrue(node.GetTag("tAg") != null);
    }

    /* LUCENE-5099 - QueryNodeProcessorImpl should set parent to null before returning on processing */
    public virtual void TestRemoveFromParent()
    {
        BooleanQueryNode booleanNode = new BooleanQueryNode(Collections.EmptyList<IQueryNode>());
        FieldQueryNode fieldNode = new FieldQueryNode(CharBuffer.Wrap("foo"), CharBuffer.Wrap("A"), 0, 1);
        AssertNull(fieldNode.Parent);
        booleanNode.Add(fieldNode);
        AssertNotNull(fieldNode.Parent);
        fieldNode.RemoveFromParent();
        AssertNull(fieldNode.Parent);
        /* LUCENE-5805 - QueryNodeImpl.removeFromParent does a lot of work without any effect */
        AssertFalse(booleanNode.GetChildren().Contains(fieldNode));
        booleanNode.Add(fieldNode);
        AssertNotNull(fieldNode.Parent);
        booleanNode.Set(Collections.EmptyList<IQueryNode>());
        AssertNull(fieldNode.Parent);
    }

    public virtual void TestRemoveChildren()
    {
        BooleanQueryNode booleanNode = new BooleanQueryNode(Collections.EmptyList<IQueryNode>());
        FieldQueryNode fieldNode = new FieldQueryNode(CharBuffer.Wrap("foo"), CharBuffer.Wrap("A"), 0, 1);
        booleanNode.Add(fieldNode);
        AssertTrue(booleanNode.GetChildren().Count == 1);
        booleanNode.RemoveChildren(fieldNode);
        AssertTrue(booleanNode.GetChildren().Count == 0);
        AssertNull(fieldNode.Parent);
    }
}
