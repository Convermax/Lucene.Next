using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Nodes;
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

namespace Lucene.Queryparser.Flexible.Core.Processors;

public class QueryNodeProcessorPipeline : QueryNodeProcessor, IList<QueryNodeProcessor>
{
    private IList<QueryNodeProcessor> processors = new List();
    private QueryConfigHandler queryConfig;
    /// <summary>
    /// Constructs an empty query node processor pipeline.
    /// </summary>
    public QueryNodeProcessorPipeline()
    {
    }

    /// <summary>
    /// Constructs with a {@link QueryConfigHandler} object.
    /// </summary>
    public QueryNodeProcessorPipeline(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfig = queryConfigHandler;
    }

    /// <summary>
    /// For reference about this method check: {@link QueryNodeProcessor#getQueryConfigHandler()}.
    /// </summary>
    /// <returns>QueryConfigHandler the query configuration handler to be set.</returns>
    /// <remarks>
    /// @seeQueryNodeProcessor#setQueryConfigHandler(QueryConfigHandler)
    /// @seeQueryConfigHandler
    /// </remarks>
    public virtual QueryConfigHandler GetQueryConfigHandler()
    {
        return this.queryConfig;
    }

    /// <summary>
    /// For reference about this method check: {@link QueryNodeProcessor#process(QueryNode)}.
    /// </summary>
    /// <param name = "queryTree">the query node tree to be processed</param>
    /// <exception cref = "QueryNodeException">if something goes wrong during the query node processing</exception>
    /// <remarks>@seeQueryNode</remarks>
    public virtual QueryNode Process(QueryNode queryTree)
    {
        foreach (QueryNodeProcessor processor in this.processors)
        {
            queryTree = processor.Process(queryTree);
        }

        return queryTree;
    }

    /// <summary>
    /// For reference about this method check: {@link
    /// QueryNodeProcessor#setQueryConfigHandler(QueryConfigHandler)}.
    /// </summary>
    /// <param name = "queryConfigHandler">the query configuration handler to be set.</param>
    /// <remarks>
    /// @seeQueryNodeProcessor#getQueryConfigHandler()
    /// @seeQueryConfigHandler
    /// </remarks>
    public virtual void SetQueryConfigHandler(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfig = queryConfigHandler;
        foreach (QueryNodeProcessor processor in this.processors)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#add(Object)</remarks>
    public virtual bool Add(QueryNodeProcessor processor)
    {
        bool added = this.processors.Add(processor);
        if (added)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }

        return added;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#add(int, Object)</remarks>
    public virtual void Add(int index, QueryNodeProcessor processor)
    {
        this.processors.Add(index, processor);
        processor.SetQueryConfigHandler(this.queryConfig);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#addAll(Collection)</remarks>
    public virtual bool AddAll(Collection<QueryNodeProcessor> c)
    {
        bool anyAdded = this.processors.AddAll(c);
        foreach (QueryNodeProcessor processor in c)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }

        return anyAdded;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#addAll(int, Collection)</remarks>
    public virtual bool AddAll(int index, Collection<QueryNodeProcessor> c)
    {
        bool anyAdded = this.processors.AddAll(index, c);
        foreach (QueryNodeProcessor processor in c)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }

        return anyAdded;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#clear()</remarks>
    public virtual void Clear()
    {
        this.processors.Clear();
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#contains(Object)</remarks>
    public virtual bool Contains(object o)
    {
        return this.processors.Contains(o);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#containsAll(Collection)</remarks>
    public virtual bool ContainsAll(Collection<object> c)
    {
        return this.processors.ContainsAll(c);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#get(int)</remarks>
    public virtual QueryNodeProcessor Get(int index)
    {
        return this.processors[index];
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#indexOf(Object)</remarks>
    public virtual int IndexOf(object o)
    {
        return this.processors.IndexOf(o);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#isEmpty()</remarks>
    public virtual bool IsEmpty()
    {
        return this.processors.IsEmpty();
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#iterator()</remarks>
    public virtual IEnumerator<QueryNodeProcessor> GetEnumerator()
    {
        return this.processors.GetEnumerator();
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#lastIndexOf(Object)</remarks>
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

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#remove(Object)</remarks>
    public virtual bool Remove(object o)
    {
        return this.processors.Remove(o);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#remove(int)</remarks>
    public virtual QueryNodeProcessor Remove(int index)
    {
        return this.processors.Remove(index);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#removeAll(Collection)</remarks>
    public virtual bool RemoveAll(Collection<object> c)
    {
        return this.processors.RemoveAll(c);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#retainAll(Collection)</remarks>
    public virtual bool RetainAll(Collection<object> c)
    {
        return this.processors.RetainAll(c);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#set(int, Object)</remarks>
    public virtual QueryNodeProcessor Set(int index, QueryNodeProcessor processor)
    {
        QueryNodeProcessor oldProcessor = this.processors[index] = processor;
        if (oldProcessor != processor)
        {
            processor.SetQueryConfigHandler(this.queryConfig);
        }

        return oldProcessor;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#size()</remarks>
    public virtual int Size()
    {
        return this.processors.Count;
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#subList(int, int)</remarks>
    public virtual IList<QueryNodeProcessor> SubList(int fromIndex, int toIndex)
    {
        return this.processors.SubList(fromIndex, toIndex);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#toArray(Object[])</remarks>
    public virtual T[] ToArray<T>(T[] array)
    {
        return this.processors.ToArray(array);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@seeList#toArray()</remarks>
    public virtual object[] ToArray()
    {
        return this.processors.ToArray();
    }

    public int IndexOf(Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor item)
    {
        throw new NotImplementedException();
    }

    public void Insert(int index, Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor item)
    {
        throw new NotImplementedException();
    }

    public void RemoveAt(int index)
    {
        throw new NotImplementedException();
    }

    public Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor this[int index]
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

    public bool Contains(Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor item)
    {
        throw new NotImplementedException();
    }

    public void CopyTo(Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor[] array, int arrayIndex)
    {
        throw new NotImplementedException();
    }

    public bool Remove(Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor item)
    {
        throw new NotImplementedException();
    }

    int System.Collections.Generic.ICollection<Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor>.Count
    {
        get
        {
            throw new NotImplementedException();
        }
    }

    bool System.Collections.Generic.ICollection<Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor>.IsReadOnly
    {
        get
        {
            throw new NotImplementedException();
        }
    }

    void System.Collections.Generic.ICollection<Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor>.Add(Lucene.Queryparser.Flexible.Core.Processors.QueryNodeProcessor item)
    {
        return Add(item);
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
