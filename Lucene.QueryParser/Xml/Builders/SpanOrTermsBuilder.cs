using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Queryparser.Xml;
using Org.W3c.Dom;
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

namespace Lucene.Queryparser.Xml.Builders;
public class SpanOrTermsBuilder : SpanBuilderBase
{
    private readonly Analyzer analyzer;
    public SpanOrTermsBuilder(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    public override SpanQuery GetSpanQuery(Element e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string value = DOMUtils.GetNonBlankTextOrFail(e);
        IList<SpanQuery> clausesList = new List();
        try
        {
            using (TokenStream ts = analyzer.TokenStream(fieldName, value))
            {
                TermToBytesRefAttribute termAtt = ts.AddAttribute(typeof(TermToBytesRefAttribute));
                ts.Reset();
                while (ts.IncrementToken())
                {
                    SpanTermQuery stq = new SpanTermQuery(new Term(fieldName, termAtt.GetBytesRef()));
                    clausesList.Add(stq);
                }

                ts.End();
                return new SpanOrQuery(clausesList.ToArray(new SpanQuery[clausesList.Count]));
            }
        }
        catch (System.IO.IOException ioe)
        {
            throw new ParserException("IOException parsing value:" + value, ioe);
        }
    }
}