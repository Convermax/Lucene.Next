using Lucene.Index;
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

public class TermQueryBuilder : QueryBuilder
{
    public virtual Query GetQuery(Element e)
    {
        string field = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string value = DOMUtils.GetNonBlankTextOrFail(e);
        Query tq = new TermQuery(new Term(field, value));
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            tq = new BoostQuery(tq, boost);
        }

        return tq;
    }
}
