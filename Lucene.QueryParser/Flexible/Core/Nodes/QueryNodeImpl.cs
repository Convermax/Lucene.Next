using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.QueryParsers.Flexible.Messages;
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

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="QueryNodeImpl"/> is the default implementation of the interface <see cref="IQueryNode"/>
/// </summary>
public abstract class QueryNodeImpl : IQueryNode, ICloneable
{
    /* index default field */
    // TODO remove PLAINTEXT_FIELD_NAME replacing it with configuration APIs
    public static readonly string PLAINTEXT_FIELD_NAME = "_plain";
    private bool isLeaf = true;
    private Dictionary<string, object> tags = new Dictionary();
    private IList<IQueryNode> clauses = null;
    protected virtual void Allocate()
    {
        if (this.clauses == null)
        {
            this.clauses = new List();
        }
        else
        {
            this.clauses.Clear();
        }
    }

    public void Add(IQueryNode child)
    {
        if (IsLeaf() || this.clauses == null || child == null)
        {
            throw new ArgumentException(NLS.GetLocalizedMessage(QueryParserMessages.NODE_ACTION_NOT_SUPPORTED));
        }

        this.clauses.Add(child);
        ((QueryNodeImpl)(child)).SetParent(this);
    }

    public void Add(IList<IQueryNode> children)
    {
        if (IsLeaf() || this.clauses == null)
        {
            throw new ArgumentException(NLS.GetLocalizedMessage(QueryParserMessages.NODE_ACTION_NOT_SUPPORTED));
        }

        foreach (IQueryNode child in children)
        {
            Add(child);
        }
    }

    public virtual bool IsLeaf()
    {
        return this.isLeaf;
    }

    public void Set(IList<IQueryNode> children)
    {
        if (IsLeaf() || this.clauses == null)
        {
            ResourceBundle bundle = ResourceBundle.GetBundle("org.apache.lucene.queryParser.messages.QueryParserMessages", Locale.GetDefault());
            string message = bundle.GetObject("Q0008E.NODE_ACTION_NOT_SUPPORTED").ToString();
            throw new ArgumentException(message);
        }

        // reset parent value
        foreach (IQueryNode child in children)
        {
            child.RemoveFromParent();
        }

        List<IQueryNode> existingChildren = new List(GetChildren());
        foreach (IQueryNode existingChild in existingChildren)
        {
            existingChild.RemoveFromParent();
        }

        // allocate new children list
        Allocate();
        // add new children and set parent
        Add(children);
    }

    public virtual IQueryNode CloneTree()
    {
        QueryNodeImpl clone = (QueryNodeImpl)(base.Clone());
        clone.isLeaf = this.isLeaf;
        // Reset all tags
        clone.tags = new Dictionary();
        // copy children
        if (this.clauses != null)
        {
            IList<IQueryNode> localClauses = new List();
            foreach (IQueryNode clause in this.clauses)
            {
                localClauses.Add(clause.CloneTree());
            }

            clone.clauses = localClauses;
        }

        return clone;
    }

    public virtual IQueryNode Clone()
    {
        return CloneTree();
    }

    protected virtual void SetLeaf(bool isLeaf)
    {
        this.isLeaf = isLeaf;
    }

    /// <summary>
    /// </summary>
    /// <returns>a List for QueryNode object. Returns null, for nodes that do not contain children. All
    ///     leaf Nodes return null.</returns>
    public IList<IQueryNode> GetChildren()
    {
        if (IsLeaf() || this.clauses == null)
        {
            return null;
        }

        return new List(this.clauses);
    }

    public virtual void SetTag(string tagName, object value)
    {
        this.tags.Put(tagName.ToLowerCase(Locale.ROOT), value);
    }

    public virtual void UnsetTag(string tagName)
    {
        this.tags.Remove(tagName.ToLowerCase(Locale.ROOT));
    }

    /// <summary>
    /// verify if a node contains a tag
    /// </summary>
    public virtual bool ContainsTag(string tagName)
    {
        return this.tags.ContainsKey(tagName.ToLowerCase(Locale.ROOT));
    }

    public virtual object GetTag(string tagName)
    {
        return this.tags[tagName.ToLowerCase(Locale.ROOT)];
    }

    private IQueryNode parent = null;
    private void SetParent(IQueryNode parent)
    {
        if (this.parent != parent)
        {
            this.RemoveFromParent();
            this.parent = parent;
        }
    }

    public virtual IQueryNode GetParent()
    {
        return this.parent;
    }

    protected virtual bool IsRoot()
    {
        return GetParent() == null;
    }

    /// <summary>
    /// If set to true the method toQueryString will not write field names
    /// </summary>
    protected bool toQueryStringIgnoreFields = false;
    // TODO: remove this method, it's commonly used by {@link
    // #toQueryString(org.apache.lucene.queryParser.core.parser.EscapeQuerySyntax)}
    // to figure out what is the default field, however, {@link
    // #toQueryString(org.apache.lucene.queryParser.core.parser.EscapeQuerySyntax)}
    // should receive the default field value directly by parameter
    /// <summary>
    /// This method is use toQueryString to detect if fld is the default field
    /// </summary>
    /// <param name="fld">- field name</param>
    /// <returns>true if fld is the default field</returns>
    protected virtual bool IsDefaultField(ICharSequence fld)
    {
        if (this.toQueryStringIgnoreFields)
            return true;
        if (fld == null)
            return true;
        if (QueryNodeImpl.PLAINTEXT_FIELD_NAME.Equals(StringUtils.ToString(fld)))
            return true;
        return false;
    }

    /// <summary>
    /// <para>
    /// Every implementation of this class should return pseudo xml like this:
    /// </para>
    /// <para>
    /// For FieldQueryNode: &lt;field start='1' end='2' field='subject' text='foo'/&gt;
    /// </para>
    /// </summary>
    /// <remarks>@seeorg.apache.lucene.queryparser.flexible.core.nodes.QueryNode#toString()</remarks>
    public override string ToString()
    {
        return base.ToString();
    }

    /// <summary>
    /// Returns a map containing all tags attached to this query node.
    /// </summary>
    /// <returns>a map containing all tags attached to this query node</returns>
    public virtual Dictionary<string, object> GetTagMap()
    {
        return (Dictionary<string, object>)(this.tags.Clone());
    }

    public virtual void RemoveChildren(IQueryNode childNode)
    {
        IEnumerator<IQueryNode> it = this.clauses.GetEnumerator();
        while (it.HasNext())
        {
            if (it.Next() == childNode)
            {
                it.Remove();
            }
        }

        childNode.RemoveFromParent();
    }

    public virtual void RemoveFromParent()
    {
        if (this.parent != null)
        {
            IQueryNode parent = this.parent;
            this.parent = null;
            parent.RemoveChildren(this);
        }
    }

    public abstract ICharSequence ToQueryString(Lucene.QueryParsers.Flexible.Core.Parser.IEscapeQuerySyntax escapeSyntaxParser);
    object System.ICloneable.Clone()
    {
        return Clone();
    }
}
