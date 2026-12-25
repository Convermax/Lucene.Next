using Lucene.Index;
using Lucene.Queries.Payloads;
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
/// Builder for <see cref="PayloadScoreQuery"/>
/// </summary>
public class BoostingTermBuilder : SpanBuilderBase
{
    public override SpanQuery GetSpanQuery(Element e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string value = DOMUtils.GetNonBlankTextOrFail(e);
        // TODO make function and decoder pluggable somehow?
        return new PayloadScoreQuery(new SpanTermQuery(new Term(fieldName, value)), new AveragePayloadFunction(), IPayloadDecoder.FLOAT_DECODER);
    }
}
