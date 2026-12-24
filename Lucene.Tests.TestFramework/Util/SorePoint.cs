namespace Lucene.Tests.Util;

public enum SorePoint
{
    // STATIC_INITIALIZER, // I assume this will result in JUnit failure to load a suite.
    BEFORE_CLASS,
    INITIALIZER,
    RULE,
    BEFORE,
    TEST,
    AFTER,
    AFTER_CLASS
}
