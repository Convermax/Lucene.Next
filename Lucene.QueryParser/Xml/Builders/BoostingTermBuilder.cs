using Lucene.Index;
using Lucene.Queries.Payloads;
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

public class BoostingTermBuilder : SpanBuilderBase
{
    public override SpanQuery GetSpanQuery(Element e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string value = DOMUtils.GetNonBlankTextOrFail(e);
        // TODO make function and decoder pluggable somehow?
        return new PayloadScoreQuery(new SpanTermQuery(new Term(fieldName, value)), new AveragePayloadFunction(), PayloadDecoder.FLOAT_DECODER);
    }
}
