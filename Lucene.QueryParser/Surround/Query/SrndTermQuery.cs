using Lucene.Index;
using Lucene.Util;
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
public class SrndTermQuery : SimpleTerm
{
    public SrndTermQuery(string termText, bool quoted) : base(quoted)
    {
        this.termText = termText;
    }

    private readonly string termText;
    public virtual string GetTermText()
    {
        return termText;
    }

    public virtual Term GetLuceneTerm(string fieldName)
    {
        return new Term(fieldName, GetTermText());
    }

    public override string ToStringUnquoted()
    {
        return GetTermText();
    }

    public override void VisitMatchingTerms(IndexReader reader, string fieldName, MatchingTermVisitor mtv)
    {
        /* check term presence in index here for symmetry with other SimpleTerm's */
        Terms terms = MultiTerms.GetTerms(reader, fieldName);
        if (terms != null)
        {
            Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            TermsEnum.SeekStatus status = termsEnum.SeekCeil(new BytesRef(GetTermText()));
            if (status == TermsEnum.SeekStatus.FOUND)
            {
                mtv.VisitMatchingTerm(GetLuceneTerm(fieldName));
            }
        }
    }
}