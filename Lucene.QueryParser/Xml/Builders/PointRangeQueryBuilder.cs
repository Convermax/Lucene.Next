using Lucene.Document;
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

public class PointRangeQueryBuilder : QueryBuilder
{
    public virtual Query GetQuery(Element e)
    {
        string field = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string lowerTerm = DOMUtils.GetAttribute(e, "lowerTerm", null);
        string upperTerm = DOMUtils.GetAttribute(e, "upperTerm", null);
        string type = DOMUtils.GetAttribute(e, "type", "int").ToLowerCase(Locale.ROOT);
        try
        {
            return type switch
            {
                "int" => IntPoint.NewRangeQuery(field, (lowerTerm == null ? int.MinValue : int.Parse(lowerTerm)), (upperTerm == null ? int.MaxValue : int.Parse(upperTerm))),
                "long" => LongPoint.NewRangeQuery(field, (lowerTerm == null ? long.MinValue : long.Parse(lowerTerm)), (upperTerm == null ? long.MaxValue : long.Parse(upperTerm))),
                "double" => DoublePoint.NewRangeQuery(field, (lowerTerm == null ? double.NegativeInfinity : Double.ParseDouble(lowerTerm)), (upperTerm == null ? double.PositiveInfinity : Double.ParseDouble(upperTerm))),
                "float" => FloatPoint.NewRangeQuery(field, (lowerTerm == null ? Float.NEGATIVE_INFINITY : Float.ParseFloat(lowerTerm)), (upperTerm == null ? Float.POSITIVE_INFINITY : Float.ParseFloat(upperTerm))),
                _ => new ParserException("type attribute must be one of: [long, int, double, float]")
            };
        }
        catch (Exception nfe) when (nfe is FormatException or OverflowException)
        {
            throw new ParserException("Could not parse lowerTerm or upperTerm into a number", nfe);
        }
    }
}
