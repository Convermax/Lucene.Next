using System.Collections;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;

namespace Lucene.QueryParsers.Flexible.Core.Processors;

public class QueryNodeProcessorPipeline : IQueryNodeProcessor, IList<IQueryNodeProcessor>
{
    private readonly List<IQueryNodeProcessor> processors = new();
    private QueryConfigHandler queryConfig;

    public QueryNodeProcessorPipeline()
    {
    }

    public QueryNodeProcessorPipeline(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfig = queryConfigHandler;
    }

    public virtual QueryConfigHandler QueryConfigHandler
    {
        get => this.queryConfig;
        set
        {
            this.queryConfig = value;
            foreach (IQueryNodeProcessor processor in this.processors)
            {
                processor.QueryConfigHandler = this.queryConfig;
            }
        }
    }

    public virtual IQueryNode Process(IQueryNode queryTree)
    {
        foreach (IQueryNodeProcessor processor in this.processors)
        {
            queryTree = processor.Process(queryTree);
        }

        return queryTree;
    }

    public virtual void Add(IQueryNodeProcessor processor)
    {
        this.processors.Add(processor);
        processor.QueryConfigHandler = this.queryConfig;
    }

    public virtual void Insert(int index, IQueryNodeProcessor processor)
    {
        this.processors.Insert(index, processor);
        processor.QueryConfigHandler = this.queryConfig;
    }

    public virtual void AddRange(IEnumerable<IQueryNodeProcessor> c)
    {
        foreach (IQueryNodeProcessor processor in c)
        {
            Add(processor);
        }
    }

    public virtual void Clear()
    {
        this.processors.Clear();
    }

    public virtual bool Contains(IQueryNodeProcessor item)
    {
        return this.processors.Contains(item);
    }

    public virtual void CopyTo(IQueryNodeProcessor[] array, int arrayIndex)
    {
        this.processors.CopyTo(array, arrayIndex);
    }

    public virtual IQueryNodeProcessor this[int index]
    {
        get => this.processors[index];
        set
        {
            IQueryNodeProcessor oldProcessor = this.processors[index];
            this.processors[index] = value;
            if (!ReferenceEquals(oldProcessor, value))
            {
                value.QueryConfigHandler = this.queryConfig;
            }
        }
    }

    public virtual int IndexOf(IQueryNodeProcessor item)
    {
        return this.processors.IndexOf(item);
    }

    public virtual bool IsReadOnly => false;

    public virtual IEnumerator<IQueryNodeProcessor> GetEnumerator()
    {
        return this.processors.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public virtual bool Remove(IQueryNodeProcessor item)
    {
        return this.processors.Remove(item);
    }

    public virtual void RemoveAt(int index)
    {
        this.processors.RemoveAt(index);
    }

    public virtual int Count => this.processors.Count;
}
