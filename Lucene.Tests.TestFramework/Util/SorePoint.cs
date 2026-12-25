namespace Lucene.Tests.Util;

public enum SorePoint
{
    // STATIC_INITIALIZER, // I assume this will result in JUnit failure to load a suite.
    BeforeClass,
    Initializer,
    Rule,
    Before,
    Test,
    After,
    AfterClass
}
