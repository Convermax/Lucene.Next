namespace Lucene.Util;

/// <summary>
/// Simple interface to map one float to another (useful in scaling scores).
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public delegate float FloatToFloatFunction(float f);
