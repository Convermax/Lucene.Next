namespace Lucene.Util;

/// <summary>
/// This method gets called for every property in an <see cref="AttributeImpl"/>/<see cref="AttributeSource"/>
/// passing the class name of the <see cref="IAttribute"/>, a key and the actual value. E.g., an
/// invocation of <c>lucene.analysis.tokenattributes.CharTermAttributeImpl.ReflectWith</c> would call this
/// method once using <c>lucene.analysis.tokenattributes.CharTermAttribute.class</c> as
/// attribute class, <c>"term"</c> as key and the actual value as a String.
/// </summary>
public delegate void AttributeReflector(Type attClass, string key, object value);
