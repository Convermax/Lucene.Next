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

namespace Lucene.Search;
public abstract class Query: IEquatable<Query>
{
    readonly Type type;
    public Query()
    {
        type = GetType();
        CLASS_NAME_HASH = type.GetName().GetHashCode();
    }
    /// <summary>
    /// Prints a query to a string, with <code>field</code> assumed to be the default field and
    /// omitted.
    /// </summary>
    public abstract string ToString(string field);
    /// <summary>
    /// Prints a query to a string.
    /// </summary>
    public override string ToString()
    {
        return ToString("");
    }

    /// <summary>
    /// Expert: Constructs an appropriate Weight implementation for this query.
    /// 
    /// <p>Only implemented by primitive queries, which re-write to themselves.
    /// </summary>
    /// <param name = "scoreMode">How the produced scorers will be consumed.</param>
    /// <param name = "boost">The boost that is propagated by the parent queries.</param>
    public virtual Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        throw new NotSupportedException("Query " + this + " does not implement createWeight");
    }

    /// <summary>
    /// Expert: called to re-write queries into primitive queries. For example, a PrefixQuery will be
    /// rewritten into a BooleanQuery that consists of TermQuery instances.
    /// 
    /// <p>Callers are expected to call <code>rewrite</code> multiple times if necessary, until the
    /// rewritten query is the same as the original query.
    /// 
    /// <p>The rewrite process may be able to make use of IndexSearcher's executor and be executed in
    /// parallel if the executor is provided.
    /// </summary>
    /// <remarks>@seeIndexSearcher#rewrite(Query)</remarks>
    public virtual Query Rewrite(IndexSearcher indexSearcher)
    {
        return this;
    }

    /// <summary>
    /// Recurse through the query tree, visiting any child queries.
    /// </summary>
    /// <param name = "visitor">a QueryVisitor to be called by each query in the tree</param>
    public abstract void Visit(QueryVisitor visitor);
    /// <summary>
    /// Override and implement query instance equivalence properly in a subclass. This is required so
    /// that {@link QueryCache} works properly.
    /// 
    /// <p>Typically a query will be equal to another only if it's an instance of the same class and
    /// its document-filtering properties are identical to those of the other instance. Utility methods
    /// are provided for certain repetitive code.
    /// </summary>
    /// <remarks>
    /// @see#sameClassAs(Object)
    /// @see#classHash()
    /// </remarks>
    public abstract bool Equals(Query obj);
    //intentionally sealed to handle all comparison though Equals(Query obj)
    public sealed override bool Equals(object? obj)
    {
        if(obj is not Query q)
        {
            return false;
        }
        if(ReferenceEquals(q, this))
        {
            return true;
        }
        return Equals(q);
    }
    /// <summary>
    /// Override and implement query hash code properly in a subclass. This is required so that {@link
    /// QueryCache} works properly.
    /// </summary>
    /// <remarks>@see#equals(Object)</remarks>
    public abstract override int GetHashCode();
    /// <summary>
    /// Utility method to check whether <code>other</code> is not null and is exactly of the same class
    /// as this object's class.
    /// 
    /// <p>When this method is used in an implementation of {@link #equals(Object)}, consider using
    /// {@link #classHash()} in the implementation of {@link #hashCode} to differentiate different
    /// class.
    /// </summary>
    protected bool SameClassAs(Query other)
    {
        return other != null && type.Equals(other.type);
    }

    private readonly int CLASS_NAME_HASH;
    /// <summary>
    /// Provides a constant integer for a given class, derived from the name of the class. The
    /// rationale for not using just {@link Class#hashCode()} is that classes may be assigned different
    /// hash codes for each execution and we want hashes to be possibly consistent to facilitate
    /// debugging.
    /// </summary>
    protected int ClassHash()
    {
        return CLASS_NAME_HASH;
    }
}