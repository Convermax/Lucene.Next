using Lucene.Queryparser.Xml;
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

namespace Lucene.Queryparser.Xml.Builders;

public class MatchAllDocsQueryBuilder : QueryBuilder
{
    public virtual Query GetQuery(Element e)
    {
        return MatchAllDocsQuery.INSTANCE;
    }
}
