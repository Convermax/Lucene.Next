using Lucene.Queryparser.Flexible.Core.Parser;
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

namespace Lucene.Queryparser.Flexible.Core.Nodes;
public interface QueryNode
{
    /// <summary>
    /// convert to a query string understood by the query parser
    /// </summary>
     // TODO: this interface might be changed in the future
    CharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser);
    /// <summary>
    /// for printing
    /// </summary>
    string ToString();
    /// <summary>
    /// get Children nodes
    /// </summary>
    IList<QueryNode> GetChildren();
    /// <summary>
    /// verify if a node is a Leaf node
    /// </summary>
    bool IsLeaf();
    /// <summary>
    /// verify if a node contains a tag
    /// </summary>
    bool ContainsTag(string tagName);
    /// <summary>
    /// Returns object stored under that tag name
    /// </summary>
    object GetTag(string tagName);
    QueryNode GetParent();
    /// <summary>
    /// Recursive clone the QueryNode tree The tags are not copied to the new tree when you call the
    /// cloneTree() method
    /// </summary>
    /// <returns>the cloned tree</returns>
    QueryNode CloneTree();
    // Below are the methods that can change state of a QueryNode
    // Write Operations (not Thread Safe)
    // add a new child to a non Leaf node
    void Add(QueryNode child);
    void Add(IList<QueryNode> children);
    // reset the children of a node
    void Set(IList<QueryNode> children);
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
    /// Returns a map containing all tags attached to this query node.
    /// </summary>
    /// <returns>a map containing all tags attached to this query node</returns>
    Dictionary<string, object> GetTagMap();
    /// <summary>
    /// Removes this query node from its parent.
    /// </summary>
    void RemoveFromParent();
    /// <summary>
    /// Remove a child node
    /// </summary>
    /// <param name = "childNode">Which child to remove</param>
    void RemoveChildren(QueryNode childNode);
}