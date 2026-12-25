using Lucene.Documents;
using Lucene.Index;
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
/// <para>
/// Creates a range query across 1D <see cref="PointValues"/>. The table below specifies the required
/// attributes and the defaults if optional attributes are omitted:
///
/// <para><b>supported attributes</b></para>
/// </para>
/// <list type="table">
/// <listheader>
/// <term>Attribute name</term>
/// <description>Values</description>
/// <description>Required</description>
/// <description>Default</description>
/// </listheader>
/// <item>
/// <term>fieldName</term>
/// <description>String</description>
/// <description>Yes</description>
/// <description>N/A</description>
/// </item>
/// <item>
/// <term>lowerTerm</term>
/// <description>Specified by <c>type</c></description>
/// <description>No</description>
/// <description>Integer.MIN_VALUE Long.MIN_VALUE Float.NEGATIVE_INFINITY Double.NEGATIVE_INFINITY</description>
/// </item>
/// <item>
/// <term>upperTerm</term>
/// <description>Specified by <c>type</c></description>
/// <description>No</description>
/// <description>Integer.MAX_VALUE Long.MAX_VALUE Float.POSITIVE_INFINITY Double.POSITIVE_INFINITY</description>
/// </item>
/// <item>
/// <term>type</term>
/// <description>int, long, float, double</description>
/// <description>No</description>
/// <description>int</description>
/// </item>
/// </list>
/// <para>
/// A <see cref="ParserException"/> will be thrown if an error occurs parsing the supplied <c>lowerTerm</c> or <c>upperTerm</c> into the numeric type specified by <c>type</c>.
/// </para>
/// </summary>
public class PointRangeQueryBuilder : IQueryBuilder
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
