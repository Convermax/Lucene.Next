using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;

namespace Lucene.QueryParsers.Flexible.Core.Processors;

public abstract class QueryNodeProcessorImpl : IQueryNodeProcessor
{
    private readonly List<ChildrenList> childrenListPool = new();
    private QueryConfigHandler queryConfig;

    public QueryNodeProcessorImpl()
    {
    }

    public QueryNodeProcessorImpl(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfig = queryConfigHandler;
    }

    public virtual IQueryNode Process(IQueryNode queryTree)
    {
        return ProcessIteration(queryTree);
    }

    private IQueryNode ProcessIteration(IQueryNode queryTree)
    {
        queryTree = PreProcessNode(queryTree);
        ProcessChildren(queryTree);
        queryTree = PostProcessNode(queryTree);
        return queryTree;
    }

    protected virtual void ProcessChildren(IQueryNode queryTree)
    {
        IList<IQueryNode> children = queryTree.GetChildren();
        if (children != null && children.Count > 0)
        {
            ChildrenList newChildren = AllocateChildrenList();
            try
            {
                foreach (IQueryNode child in children)
                {
                    IQueryNode processed = ProcessIteration(child);
                    if (processed == null)
                    {
                        throw new NullReferenceException();
                    }

                    newChildren.Add(processed);
                }

                IList<IQueryNode> orderedChildrenList = SetChildrenOrder(newChildren);
                queryTree.Set(orderedChildrenList);
            }
            finally
            {
                newChildren.beingUsed = false;
            }
        }
    }

    private ChildrenList AllocateChildrenList()
    {
        ChildrenList list = null;
        foreach (ChildrenList auxList in this.childrenListPool)
        {
            if (!auxList.beingUsed)
            {
                list = auxList;
                list.Clear();
                break;
            }
        }

        if (list == null)
        {
            list = new ChildrenList();
            this.childrenListPool.Add(list);
        }

        list.beingUsed = true;
        return list;
    }

    public virtual QueryConfigHandler QueryConfigHandler
    {
        get => this.queryConfig;
        set => this.queryConfig = value;
    }

    protected abstract IQueryNode PreProcessNode(IQueryNode node);
    protected abstract IQueryNode PostProcessNode(IQueryNode node);
    protected abstract IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children);

    private sealed class ChildrenList : List<IQueryNode>
    {
        internal bool beingUsed;
    }
}
