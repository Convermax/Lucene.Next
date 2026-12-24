using Lucene.Queryparser.Xml;
using Lucene.Search;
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

public class RangeQueryBuilder : QueryBuilder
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
