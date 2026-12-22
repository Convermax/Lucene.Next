using J2N;

namespace System;

public class MethodOrdererContext
{
    public Optional<string> GetConfigurationParameter(string key) => Optional<string>.Empty();

    public Type GetTestClass() => throw new NotImplementedException();

    public IList<object> GetMethodDescriptors() => new List<object>();
}
