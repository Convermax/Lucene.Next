using System.Collections.Concurrent;
using System.Reflection;
using J2N;

namespace System;

public class ExtensionContext
{
    private readonly ConcurrentDictionary<object, object?> store = new();

    public class Namespace
    {
        public static Namespace Create(params object[] parts) => new Namespace();
    }

    public class Store
    {
        private readonly ConcurrentDictionary<object, object?> values = new();

        public void Put(object key, object? value) => values[key] = value;

        public object? Get(object key) => values.TryGetValue(key, out var v) ? v : null;
    }

    public Store GetStore(Namespace ns) => new Store();

    public Optional<Exception> GetExecutionException() => Optional<Exception>.Empty();

    public Optional<Type> GetTestClass() => Optional<Type>.Empty();

    public Type GetRequiredTestClass() => throw new NotImplementedException();

    public Optional<MethodInfo> GetTestMethod() => Optional<MethodInfo>.Empty();

    public MethodInfo GetRequiredTestMethod() => throw new NotImplementedException();

    public Optional<AnnotatedElement> GetElement() => Optional<AnnotatedElement>.Empty();

    public Optional<string> GetConfigurationParameter(string key) => Optional<string>.Empty();

    public Optional<T> GetConfigurationParameter<T>(string key, Func<string, T> transformer) => Optional<T>.Empty();

    public ExecutableInvoker GetExecutableInvoker() => new ExecutableInvoker();

    public ExecutionMode GetExecutionMode() => ExecutionMode.SAME_THREAD;
}

public class AnnotatedElement
{
}

public sealed class ActionDisposable : IDisposable
{
    private readonly Action action;

    public ActionDisposable(Action action)
    {
        this.action = action;
    }

    public void Dispose() => action();
}
