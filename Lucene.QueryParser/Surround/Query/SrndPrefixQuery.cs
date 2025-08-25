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
public class SrndPrefixQuery : SimpleTerm
{
    private readonly CompiledAutomaton compiled;
    public SrndPrefixQuery(string prefix, bool quoted, char truncator) : base(quoted)
    {
        this.prefix = prefix;
        compiled = new CompiledAutomaton(PrefixQuery.ToAutomaton(new BytesRef(prefix)), true, true, true);
        this.truncator = truncator;
    }

    private readonly string prefix;
    public virtual string GetPrefix()
    {
        return prefix;
    }

    private readonly char truncator;
    public virtual char GetSuffixOperator()
    {
        return truncator;
    }

    public override string ToStringUnquoted()
    {
        return GetPrefix();
    }

    protected override void SuffixToString(StringBuilder r)
    {
        r.Append(GetSuffixOperator());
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