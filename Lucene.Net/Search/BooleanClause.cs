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
public record BooleanClause(Query query, Lucene.Search.BooleanClause.Occur occur):ValidatedRecord
{
    /// <summary>
    /// Specifies how clauses are to occur in matching documents.
    /// </summary>
    public enum Occur
    {
        /// <summary>
        /// Use this operator for clauses that <i>must</i> appear in the matching documents.
        /// </summary>
         // /**
        //  * Use this operator for clauses that <i>must</i> appear in the matching documents.
        //  */
        // MUST {
        // 
        //     @Override
        //     public String toString() {
        //         return "+";
        //     }
        // }
        // 
        MUST,
        /// <summary>
        /// Like {@link #MUST} except that these clauses do not participate in scoring.
        /// </summary>
         // /**
        //  * Like {@link #MUST} except that these clauses do not participate in scoring.
        //  */
        // FILTER {
        // 
        //     @Override
        //     public String toString() {
        //         return "#";
        //     }
        // }
        // 
        FILTER,
        /// <summary>
        /// Use this operator for clauses that <i>should</i> appear in the matching documents. For a
        /// BooleanQuery with no <code>MUST</code> clauses one or more <code>SHOULD</code> clauses must
        /// match a document for the BooleanQuery to match.
        /// </summary>
        /// <remarks>@seeBooleanQuery.Builder#setMinimumNumberShouldMatch</remarks>
         // /**
        //  * Use this operator for clauses that <i>should</i> appear in the matching documents. For a
        //  * BooleanQuery with no <code>MUST</code> clauses one or more <code>SHOULD</code> clauses must
        //  * match a document for the BooleanQuery to match.
        //  *
        //  * @see BooleanQuery.Builder#setMinimumNumberShouldMatch
        //  */
        // SHOULD {
        // 
        //     @Override
        //     public String toString() {
        //         return "";
        //     }
        // }
        // 
        SHOULD,
        /// <summary>
        /// Use this operator for clauses that <i>must not</i> appear in the matching documents. Note
        /// that it is not possible to search for queries that only consist of a <code>MUST_NOT</code>
        /// clause. These clauses do not contribute to the score of documents.
        /// </summary>
         // /**
        //  * Use this operator for clauses that <i>must not</i> appear in the matching documents. Note
        //  * that it is not possible to search for queries that only consist of a <code>MUST_NOT</code>
        //  * clause. These clauses do not contribute to the score of documents.
        //  */
        // MUST_NOT {
        // 
        //     @Override
        //     public String toString() {
        //         return "-";
        //     }
        // }
        // 
        MUST_NOT
    }

    /// <summary>
    /// Constructs a BooleanClause.
    /// </summary>
    protected override void Validate()
    {
        Objects.RequireNonNull(query, "Query must not be null");
        Objects.RequireNonNull(occur, "Occur must not be null");
    }

    public virtual bool IsProhibited()
    {
        return Occur.MUST_NOT == occur;
    }

    public virtual bool IsRequired()
    {
        return occur == Occur.MUST || occur == Occur.FILTER;
    }

    public virtual bool IsScoring()
    {
        return occur == Occur.MUST || occur == Occur.SHOULD;
    }
}

public static class OccurHelper
{
    public static string Name(this BooleanClause.Occur occur)
    {
        switch (occur)
        {
            case BooleanClause.Occur.MUST:
                return "+";
            case BooleanClause.Occur.FILTER:
                return "#";
            case BooleanClause.Occur.SHOULD:
                return string.Empty;
            case BooleanClause.Occur.MUST_NOT:
                return "-";
            default:
                throw new NotImplementedException();
        }
    }
}