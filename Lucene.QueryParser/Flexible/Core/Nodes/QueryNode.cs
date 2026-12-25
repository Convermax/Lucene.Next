using Lucene.QueryParsers.Flexible.Core.Parser;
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
/// A <see cref="IQueryNode"/> is a interface implemented by all nodes on a QueryNode tree.
/// </summary>
public interface IQueryNode
{
    /// <summary>
    /// convert to a query string understood by the query parser
    /// </summary>
    CharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser);
    /// <summary>
    /// for printing
    /// </summary>
    string ToString();
    /// <summary>
    /// get Children nodes
    /// </summary>
    IList<IQueryNode> GetChildren();
    /// <summary>
    /// verify if a node is a Leaf node
    /// </summary>
    bool IsLeaf { get; }
    /// <summary>
    /// verify if a node contains a tag
    /// </summary>
    bool ContainsTag(string tagName);
    /// <summary>
    /// Returns object stored under that tag name
    /// </summary>
    object GetTag(string tagName);
    IQueryNode Parent { get; }
    /// <summary>
    /// Recursive clone the QueryNode tree. The tags are not copied to the new tree when you call the
    /// cloneTree() method.
    /// </summary>
    /// <returns>the cloned tree</returns>
    IQueryNode CloneTree();
    // Below are the methods that can change state of a QueryNode
    // Write Operations (not Thread Safe)
    /// <summary>
    /// add a new child to a non Leaf node
    /// </summary>
    void Add(IQueryNode child);
    void Add(IList<IQueryNode> children);
    /// <summary>
    /// reset the children of a node
    /// </summary>
    void Set(IList<IQueryNode> children);
    /// <summary>
    /// Associate the specified value with the specified tagName. If the tagName already exists, the
    /// old value is replaced. The tagName and value cannot be null. tagName will be converted to
    /// lowercase.
    /// </summary>
    void SetTag(string tagName, object value);
    /// <summary>
    /// Unset a tag. tagName will be converted to lowercase.
    /// </summary>
    void UnsetTag(string tagName);
    /// <summary>
    /// </summary>
    /// <returns>a map containing all tags attached to this query node</returns>
    Dictionary<string, object> TagMap { get; }
    /// <summary>
    /// Removes this query node from its parent.
    /// </summary>
    void RemoveFromParent();
    /// <summary>
    /// Remove a child node
    /// </summary>
    /// <param name = "childNode">Which child to remove</param>
    void RemoveChildren(IQueryNode childNode);
}
