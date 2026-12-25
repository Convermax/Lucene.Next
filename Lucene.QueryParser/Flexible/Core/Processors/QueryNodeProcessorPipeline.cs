using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Core.Processors;

/// <summary>
/// <para>
/// A <see cref="QueryNodeProcessorPipeline"/> class should be used to build a query node processor
/// pipeline.
/// </para>
/// <para>
/// When a query node tree is processed using this class, it passes the query node tree to each
/// processor on the pipeline and the result from each processor is passed to the next one, always
/// following the order the processors were on the pipeline.
/// </para>
/// <para>
/// When a <see cref="QueryConfigHandler"/> object is set on a <see cref="QueryNodeProcessorPipeline"/>, it
/// also takes care of setting this <see cref="QueryConfigHandler"/> on all processor on pipeline.
/// </para>
/// </summary>
public class QueryNodeProcessorPipeline : IQueryNodeProcessor, IList<IQueryNodeProcessor>
{
    private IList<IQueryNodeProcessor> processors = new List();
    private QueryConfigHandler queryConfig;
    /// <summary>
    /// Constructs an empty query node processor pipeline.
    /// </summary>
    public QueryNodeProcessorPipeline()
    {
    }

    /// <summary>
    /// Constructs with a <see cref="QueryConfigHandler"/> object.
    /// </summary>
    public QueryNodeProcessorPipeline(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfig = queryConfigHandler;
    }

    /// <summary>
    /// For reference about this method check: <c>QueryNodeProcessor.GetQueryConfigHandler()</c>.
    /// </summary>
    /// <returns>QueryConfigHandler the query configuration handler to be set.</returns>
    /// <remarks>See <c>QueryNodeProcessor.SetQueryConfigHandler(QueryConfigHandler)</c></remarks>
    /// <seealso cref="QueryConfigHandler"/>
    public virtual QueryConfigHandler GetQueryConfigHandler()
    {
        return this.queryConfig;
    }

    /// <summary>
    /// For reference about this method check: <c>QueryNodeProcessor.Process(QueryNode)</c>.
    /// </summary>
    /// <param name="queryTree">the query node tree to be processed</param>
    /// <exception cref="QueryNodeException">if something goes wrong during the query node processing</exception>
    /// <seealso cref="IQueryNode"/>
    public virtual IQueryNode Process(IQueryNode queryTree)
    {
        foreach (IQueryNodeProcessor processor in this.processors)
        {
            queryTree = processor.Process(queryTree);
        }

        return queryTree;
    }

    /// <summary>
    /// For reference about this method check: <c>QueryNodeProcessor.SetQueryConfigHandler(QueryConfigHandler)</c>.
    /// </summary>
    /// <param name="queryConfigHandler">the query configuration handler to be set.</param>
    /// <remarks>See <c>QueryNodeProcessor.GetQueryConfigHandler()</c></remarks>
    /// <seealso cref="QueryConfigHandler"/>
    public virtual void SetQueryConfigHandler(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfig = queryConfigHandler;
        foreach (IQueryNodeProcessor processor in this.processors)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }
    }

    /// <remarks>See <c>IList.Add(object)</c></remarks>
    public virtual bool Add(IQueryNodeProcessor processor)
    {
        bool added = this.processors.Add(processor);
        if (added)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }

        return added;
    }

    /// <remarks>See <c>IList.Add(int, object)</c></remarks>
    public virtual void Add(int index, IQueryNodeProcessor processor)
    {
        this.processors.Add(index, processor);
        processor.SetQueryConfigHandler(this.queryConfig);
    }

    /// <remarks>See <c>IList.AddAll(ICollection)</c></remarks>
    public virtual bool AddAll(Collection<IQueryNodeProcessor> c)
    {
        bool anyAdded = this.processors.AddAll(c);
        foreach (IQueryNodeProcessor processor in c)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }

        return anyAdded;
    }

    /// <remarks>See <c>IList.AddAll(int, ICollection)</c></remarks>
    public virtual bool AddAll(int index, Collection<IQueryNodeProcessor> c)
    {
        bool anyAdded = this.processors.AddAll(index, c);
        foreach (IQueryNodeProcessor processor in c)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }

        return anyAdded;
    }

    /// <remarks>See <c>IList.Clear()</c></remarks>
    public virtual void Clear()
    {
        this.processors.Clear();
    }

    /// <remarks>See <c>IList.Contains(object)</c></remarks>
    public virtual bool Contains(object o)
    {
        return this.processors.Contains(o);
    }

    /// <remarks>See <c>IList.ContainsAll(ICollection)</c></remarks>
    public virtual bool ContainsAll(Collection<object> c)
    {
        return this.processors.ContainsAll(c);
    }

    /// <remarks>See <c>IList.Get(int)</c></remarks>
    public virtual IQueryNodeProcessor Get(int index)
    {
        return this.processors[index];
    }

    /// <remarks>See <c>IList.IndexOf(object)</c></remarks>
    public virtual int IndexOf(object o)
    {
        return this.processors.IndexOf(o);
    }

    /// <remarks>See <c>IList.IsEmpty()</c></remarks>
    public virtual bool IsEmpty()
    {
        return this.processors.IsEmpty();
    }

    /// <remarks>See <c>IList.GetEnumerator()</c></remarks>
    public virtual IEnumerator<IQueryNodeProcessor> GetEnumerator()
    {
        return this.processors.GetEnumerator();
    }

    /// <remarks>See <c>IList.LastIndexOf(object)</c></remarks>
    public virtual int LastIndexOf(object o)
    {
        return this.processors.LastIndexOf(o);
    }

    ///// <summary>
    ///// </summary>
    ///// <remarks>@seeList#listIterator()</remarks>
    //public virtual ListIterator<QueryNodeProcessor> ListIterator()
    //{
    //    return this.processors.ListIterator();
    //}

    ///// <summary>
    ///// </summary>
    ///// <remarks>@seeList#listIterator(int)</remarks>
    //public virtual ListIterator<QueryNodeProcessor> ListIterator(int index)
    //{
    //    return this.processors.ListIterator(index);
    //}

    /// <remarks>See <c>IList.Remove(object)</c></remarks>
    public virtual bool Remove(object o)
    {
        return this.processors.Remove(o);
    }

    /// <remarks>See <c>IList.Remove(int)</c></remarks>
    public virtual IQueryNodeProcessor Remove(int index)
    {
        return this.processors.Remove(index);
    }

    /// <remarks>See <c>IList.RemoveAll(ICollection)</c></remarks>
    public virtual bool RemoveAll(Collection<object> c)
    {
        return this.processors.RemoveAll(c);
    }

    /// <remarks>See <c>IList.RetainAll(ICollection)</c></remarks>
    public virtual bool RetainAll(Collection<object> c)
    {
        return this.processors.RetainAll(c);
    }

    /// <remarks>See <c>IList.Set(int, object)</c></remarks>
    public virtual IQueryNodeProcessor Set(int index, IQueryNodeProcessor processor)
    {
        IQueryNodeProcessor oldProcessor = this.processors[index] = processor;
        if (oldProcessor != processor)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }

        return oldProcessor;
    }

    /// <remarks>See <c>IList.Size()</c></remarks>
    public virtual int Size()
    {
        return this.processors.Count;
    }

    /// <remarks>See <c>IList.SubList(int, int)</c></remarks>
    public virtual IList<IQueryNodeProcessor> SubList(int fromIndex, int toIndex)
    {
        return this.processors.SubList(fromIndex, toIndex);
    }

    /// <remarks>See <c>IList.ToArray(object[])</c></remarks>
    public virtual T[] ToArray<T>(T[] array)
    {
        return this.processors.ToArray(array);
    }

    /// <remarks>See <c>IList.ToArray()</c></remarks>
    public virtual object[] ToArray()
    {
        return this.processors.ToArray();
    }

    /// <remarks>See <c>IList.IndexOf(object)</c></remarks>
    public int IndexOf(Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor item)
    {
        throw new NotImplementedException();
    }

    public void Insert(int index, Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor item)
    {
        throw new NotImplementedException();
    }

    public void RemoveAt(int index)
    {
        throw new NotImplementedException();
    }

    public Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor this[int index]
    {
        get
        {
            throw new NotImplementedException();
        }
        set
        {
            throw new NotImplementedException();
        }
    }

    /// <remarks>See <c>IList.Contains(object)</c></remarks>
    public bool Contains(Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor item)
    {
        throw new NotImplementedException();
    }

    public void CopyTo(Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor[] array, int arrayIndex)
    {
        throw new NotImplementedException();
    }

    public bool Remove(Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor item)
    {
        throw new NotImplementedException();
    }

    int System.Collections.Generic.ICollection<Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor>.Count
    {
        get
        {
            throw new NotImplementedException();
        }
    }

    bool System.Collections.Generic.ICollection<Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor>.IsReadOnly
    {
        get
        {
            throw new NotImplementedException();
        }
    }

    /// <remarks>See <c>IList.Add(object)</c></remarks>
    void System.Collections.Generic.ICollection<Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor>.Add(Lucene.QueryParsers.Flexible.Core.Processors.IQueryNodeProcessor item)
    {
        return Add(item);
    }

    /// <remarks>See <c>IList.GetEnumerator()</c></remarks>
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
