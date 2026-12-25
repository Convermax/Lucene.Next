using Lucene.Documents;
using Lucene.QueryParsers.Flexible.Standard.Config;
using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Flexible.Standard;

public class TestPointQueryParser : LuceneTestCase
{
    public virtual void TestIntegers()
    {
        StandardQueryParser parser = new StandardQueryParser();
        Dictionary<string, PointsConfig> pointsConfig = new();
        pointsConfig["intField"] = new PointsConfig(NumberFormat.GetIntegerInstance(Locale.Root), typeof(int));
        parser.PointsConfigMap = pointsConfig;
        AssertEquals(IntPoint.NewRangeQuery("intField", 1, 3), parser.Parse("intField:[1 TO 3]", "body"));
        AssertEquals(IntPoint.NewRangeQuery("intField", 1, 1), parser.Parse("intField:1", "body"));
    }

    public virtual void TestLongs()
    {
        StandardQueryParser parser = new StandardQueryParser();
        Dictionary<string, PointsConfig> pointsConfig = new();
        pointsConfig["longField"] = new PointsConfig(NumberFormat.GetIntegerInstance(Locale.Root), typeof(long));
        parser.PointsConfigMap = pointsConfig;
        AssertEquals(LongPoint.NewRangeQuery("longField", 1, 3), parser.Parse("longField:[1 TO 3]", "body"));
        AssertEquals(LongPoint.NewRangeQuery("longField", 1, 1), parser.Parse("longField:1", "body"));
    }

    public virtual void TestFloats()
    {
        StandardQueryParser parser = new StandardQueryParser();
        Dictionary<string, PointsConfig> pointsConfig = new();
        pointsConfig["floatField"] = new PointsConfig(NumberFormat.GetNumberInstance(Locale.Root), typeof(float));
        parser.PointsConfigMap = pointsConfig;
        AssertEquals(FloatPoint.NewRangeQuery("floatField", 1.5F, 3.6F), parser.Parse("floatField:[1.5 TO 3.6]", "body"));
        AssertEquals(FloatPoint.NewRangeQuery("floatField", 1.5F, 1.5F), parser.Parse("floatField:1.5", "body"));
    }

    public virtual void TestDoubles()
    {
        StandardQueryParser parser = new StandardQueryParser();
        Dictionary<string, PointsConfig> pointsConfig = new();
        pointsConfig["doubleField"] = new PointsConfig(NumberFormat.GetNumberInstance(Locale.Root), typeof(double));
        parser.PointsConfigMap = pointsConfig;
        AssertEquals(DoublePoint.NewRangeQuery("doubleField", 1.5D, 3.6D), parser.Parse("doubleField:[1.5 TO 3.6]", "body"));
        AssertEquals(DoublePoint.NewRangeQuery("doubleField", 1.5D, 1.5D), parser.Parse("doubleField:1.5", "body"));
    }
}
