using System.Globalization;
using System.Xml;
using Lucene.Documents;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="IntPoint"/>, <see cref="LongPoint"/>, <see cref="DoublePoint"/>, and <see cref="FloatPoint"/> range queries.
/// </summary>
public class PointRangeQueryBuilder : IQueryBuilder
{
    public virtual Query GetQuery(XmlElement e)
    {
        string field = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string lowerTerm = DOMUtils.GetAttribute(e, "lowerTerm", (string)null);
        string upperTerm = DOMUtils.GetAttribute(e, "upperTerm", (string)null);
        string type = DOMUtils.GetAttribute(e, "type", "int").ToLowerInvariant();
        try
        {
            return type switch
            {
                "int" => IntPoint.NewRangeQuery(
                    field,
                    lowerTerm == null ? int.MinValue : int.Parse(lowerTerm, CultureInfo.InvariantCulture),
                    upperTerm == null ? int.MaxValue : int.Parse(upperTerm, CultureInfo.InvariantCulture)),
                "long" => LongPoint.NewRangeQuery(
                    field,
                    lowerTerm == null ? long.MinValue : long.Parse(lowerTerm, CultureInfo.InvariantCulture),
                    upperTerm == null ? long.MaxValue : long.Parse(upperTerm, CultureInfo.InvariantCulture)),
                "double" => DoublePoint.NewRangeQuery(
                    field,
                    lowerTerm == null ? double.NegativeInfinity : double.Parse(lowerTerm, NumberStyles.Float, CultureInfo.InvariantCulture),
                    upperTerm == null ? double.PositiveInfinity : double.Parse(upperTerm, NumberStyles.Float, CultureInfo.InvariantCulture)),
                "float" => FloatPoint.NewRangeQuery(
                    field,
                    lowerTerm == null ? float.NegativeInfinity : float.Parse(lowerTerm, NumberStyles.Float, CultureInfo.InvariantCulture),
                    upperTerm == null ? float.PositiveInfinity : float.Parse(upperTerm, NumberStyles.Float, CultureInfo.InvariantCulture)),
                _ => throw new ParserException("type attribute must be one of: [long, int, double, float]"),
            };
        }
        catch (Exception nfe) when (nfe is FormatException or OverflowException)
        {
            throw new ParserException("Could not parse lowerTerm or upperTerm into a number", nfe);
        }
    }
}
