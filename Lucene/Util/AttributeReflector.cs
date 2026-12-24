namespace Lucene.Util;

/// <summary>
/// This method gets called for every property in an {@link AttributeImpl}/{@link AttributeSource}
/// passing the class name of the {@link Attribute}, a key and the actual value. E.g., an
/// invocation of {@link
/// lucene.analysis.tokenattributes.CharTermAttributeImpl#reflectWith} would call this
/// method once using {@code lucene.analysis.tokenattributes.CharTermAttribute.class} as
/// attribute class, {@code "term"} as key and the actual value as a String.
/// </summary>
public delegate void AttributeReflector(Type attClass, string key, object value);
