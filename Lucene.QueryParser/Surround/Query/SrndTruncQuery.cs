using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Queryparser.Surround.Query;
public class SrndTruncQuery : SimpleTerm
{
    public SrndTruncQuery(string truncated) : base(false)
    {
        /* not quoted */
        this.truncated = truncated;
        compiled = new CompiledAutomaton(WildcardQuery.ToAutomaton(new Term(null, truncated), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT), false, true, true);
    }

    private readonly string truncated;
    private readonly CompiledAutomaton compiled;
    public virtual string GetTruncated()
    {
        return truncated;
    }

    public override string ToStringUnquoted()
    {
        return GetTruncated();
    }

    public override void VisitMatchingTerms(IndexReader reader, string fieldName, MatchingTermVisitor mtv)
    {
        Terms terms = MultiTerms.GetTerms(reader, fieldName);
        if (terms != null)
        {
            Lucene.Index.TermsEnum termsEnum = compiled.GetTermsEnum(terms);
            BytesRef br;
            while ((br = termsEnum.Next()) != null)
            {
                mtv.VisitMatchingTerm(new Term(fieldName, BytesRef.DeepCopyOf(br)));
            }
        }
    }
}