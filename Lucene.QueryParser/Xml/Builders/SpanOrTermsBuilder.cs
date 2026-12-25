using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.QueryParsers.Xml;
using Org.W3c.Dom;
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

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder that analyzes the text into a <see cref="SpanOrQuery"/>
/// </summary>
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
                ITermToBytesRefAttribute termAtt = ts.AddAttribute(typeof(ITermToBytesRefAttribute));
                ts.Reset();
                while (ts.IncrementToken())
                {
                    SpanTermQuery stq = new SpanTermQuery(new Term(fieldName, termAtt.GetBytesRef()));
                    clausesList.Add(stq);
                }

                ts.End();
                return new SpanOrQuery(clausesList.ToArray<SpanQuery[]>());
            }
        }
        catch (System.IO.IOException ioe)
        {
            throw new ParserException("IOException parsing value:" + value, ioe);
        }
    }
}
