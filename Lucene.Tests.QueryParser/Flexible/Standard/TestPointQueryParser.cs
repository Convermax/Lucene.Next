using Lucene.Document;
using Lucene.Queryparser.Flexible.Standard.Config;
using Lucene.Tests.Util;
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

namespace Lucene.Queryparser.Flexible.Standard;

public class TestPointQueryParser : LuceneTestCase
{
    public virtual void TestIntegers()
    {
        StandardQueryParser parser = new StandardQueryParser();
        Dictionary<string, PointsConfig> pointsConfig = new Dictionary();
        pointsConfig.Put("intField", new PointsConfig(NumberFormat.GetIntegerInstance(Locale.ROOT), typeof(int)));
        parser.SetPointsConfigMap(pointsConfig);
        AssertEquals(IntPoint.NewRangeQuery("intField", 1, 3), parser.Parse("intField:[1 TO 3]", "body"));
        AssertEquals(IntPoint.NewRangeQuery("intField", 1, 1), parser.Parse("intField:1", "body"));
    }

    public virtual void TestLongs()
    {
        StandardQueryParser parser = new StandardQueryParser();
        Dictionary<string, PointsConfig> pointsConfig = new Dictionary();
        pointsConfig.Put("longField", new PointsConfig(NumberFormat.GetIntegerInstance(Locale.ROOT), typeof(long)));
        parser.SetPointsConfigMap(pointsConfig);
        AssertEquals(LongPoint.NewRangeQuery("longField", 1, 3), parser.Parse("longField:[1 TO 3]", "body"));
        AssertEquals(LongPoint.NewRangeQuery("longField", 1, 1), parser.Parse("longField:1", "body"));
    }

    public virtual void TestFloats()
    {
        StandardQueryParser parser = new StandardQueryParser();
        Dictionary<string, PointsConfig> pointsConfig = new Dictionary();
        pointsConfig.Put("floatField", new PointsConfig(NumberFormat.GetNumberInstance(Locale.ROOT), typeof(float)));
        parser.SetPointsConfigMap(pointsConfig);
        AssertEquals(FloatPoint.NewRangeQuery("floatField", 1.5F, 3.6F), parser.Parse("floatField:[1.5 TO 3.6]", "body"));
        AssertEquals(FloatPoint.NewRangeQuery("floatField", 1.5F, 1.5F), parser.Parse("floatField:1.5", "body"));
    }

    public virtual void TestDoubles()
    {
        StandardQueryParser parser = new StandardQueryParser();
        Dictionary<string, PointsConfig> pointsConfig = new Dictionary();
        pointsConfig.Put("doubleField", new PointsConfig(NumberFormat.GetNumberInstance(Locale.ROOT), typeof(double)));
        parser.SetPointsConfigMap(pointsConfig);
        AssertEquals(DoublePoint.NewRangeQuery("doubleField", 1.5D, 3.6D), parser.Parse("doubleField:[1.5 TO 3.6]", "body"));
        AssertEquals(DoublePoint.NewRangeQuery("doubleField", 1.5D, 1.5D), parser.Parse("doubleField:1.5", "body"));
    }
}
