using Lucene.Index;
using Lucene.Util.Automaton;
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
public abstract class QueryVisitor
{
    /// <summary>
    /// Called by leaf queries that match on specific terms
    /// </summary>
    /// <param name = "query">the leaf query</param>
    /// <param name = "terms">the terms the query will match on</param>
    public virtual void ConsumeTerms(Query query, params Term[] terms)
    {
    }

    /// <summary>
    /// Called by leaf queries that match on a class of terms
    /// </summary>
    /// <param name = "query">the leaf query</param>
    /// <param name = "field">the field queried against</param>
    /// <param name = "automaton">a supplier for a runnable automaton defining which terms match</param>
    /// <remarks>@lucene.experimental</remarks>
    public virtual void ConsumeTermsMatching(Query query, string field, Func<ByteRunnable> automaton)
    {
        // default impl for backward compatibility
        VisitLeaf(query);
    }

    /// <summary>
    /// Called by leaf queries that do not match on terms
    /// </summary>
    /// <param name = "query">the query</param>
    public virtual void VisitLeaf(Query query)
    {
    }

    /// <summary>
    /// Whether or not this field is of interest to the visitor
    /// 
    /// <p>Implement this to avoid collecting terms from heavy queries such as {@link TermInSetQuery}
    /// that are not running on fields of interest
    /// </summary>
    public virtual bool AcceptField(string field)
    {
        return true;
    }

    /// <summary>
    /// Pulls a visitor instance for visiting child clauses of a query
    /// 
    /// <p>The default implementation returns {@code this}, unless {@code occur} is equal to {@link
    /// BooleanClause.Occur#MUST_NOT} in which case it returns {@link #EMPTY_VISITOR}
    /// </summary>
    /// <param name = "occur">the relationship between the parent and its children</param>
    /// <param name = "parent">the query visited</param>
    public virtual QueryVisitor GetSubVisitor(BooleanClause.Occur occur, Query parent)
    {
        if (occur == BooleanClause.Occur.MUST_NOT)
        {
            return EMPTY_VISITOR;
        }

        return this;
    }

    /// <summary>
    /// Builds a {@code QueryVisitor} instance that collects all terms that may match a query
    /// </summary>
    /// <param name = "termSet">a {@code Set} to add collected terms to</param>
    public static QueryVisitor TermCollector(HashSet<Term> termSet)
    {
        return new AnonymousQueryVisitor(termSet);
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            termSet.AddAll(DummyArrays.AsList(terms));
        }

        private readonly HashSet<Term> termSet;
        public AnonymousQueryVisitor(HashSet<Term> termSet)
        {
            this.termSet = termSet;
        }
    }

    /// <summary>
    /// A QueryVisitor implementation that does nothing
    /// </summary>
    public static readonly QueryVisitor EMPTY_VISITOR = new AnonymousQueryVisitor1();
    private sealed class AnonymousQueryVisitor1 : QueryVisitor
    {
        public override bool AcceptField(string field)
        {
            return false;
        }
    }
}