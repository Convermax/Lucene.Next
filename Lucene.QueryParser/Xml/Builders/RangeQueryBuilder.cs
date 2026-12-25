using Lucene.QueryParsers.Xml;
using Lucene.Search;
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
/// Builder for <see cref="TermRangeQuery"/>
/// </summary>
public class RangeQueryBuilder : IQueryBuilder
{
    public virtual Query GetQuery(Element e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritance(e, "fieldName");
        string lowerTerm = e.GetAttribute("lowerTerm");
        string upperTerm = e.GetAttribute("upperTerm");
        bool includeLower = DOMUtils.GetAttribute(e, "includeLower", true);
        bool includeUpper = DOMUtils.GetAttribute(e, "includeUpper", true);
        return TermRangeQuery.NewStringRange(fieldName, lowerTerm, upperTerm, includeLower, includeUpper);
    }
}
