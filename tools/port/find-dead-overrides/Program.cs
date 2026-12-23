using System.Reflection;
using System.Runtime.Loader;

// Lists public methods that look like overrides of an interface's default method but are never called through the interface.
// usage: dotnet run --project tools/port/find-dead-overrides -c Release -- <folder with the libraries and their packages>
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    string path = Path.Combine(folder, name.Name + ".dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
};
int found = 0, slots = 0, skipped = 0;
foreach (string path in Directory.GetFiles(folder, "Lucene*.dll").Where(path => !Path.GetFileName(path).Contains("Test")))
{
    foreach (Type definition in AssemblyLoadContext.Default.LoadFromAssemblyPath(path).GetTypes().Where(type => type.IsClass))
    {
        if (Close(definition) is not { } type)
        {
            skipped++;
            continue;
        }

        foreach (Type contract in type.GetInterfaces().Where(contract => contract.Assembly.GetName().Name is { } name && (name.StartsWith("Lucene") || name == "Dummy")))
        {
            InterfaceMapping map = type.GetInterfaceMap(contract);
            foreach ((MethodInfo declared, MethodInfo? called) in map.InterfaceMethods.Zip(map.TargetMethods).Where(pair => !pair.First.IsAbstract))
            {
                slots++;
                MethodInfo? own = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .Where(method => method.Name == declared.Name && method.GetParameters().Length == declared.GetParameters().Length)
                    .Where(method => !map.TargetMethods.Any(target => target?.MethodHandle == method.MethodHandle))
                    .MaxBy(method => Parameters(method).SequenceEqual(Parameters(declared)));
                if (own != null && called != null && called.DeclaringType != type && own.GetBaseDefinition() != called.GetBaseDefinition())
                {
                    found++;
                    Console.WriteLine($"{type}.{declared.Name}({string.Join(", ", Parameters(own))}): {contract.Name} wants ({string.Join(", ", Parameters(declared))}) and calls {called.DeclaringType}");
                }
            }
        }
    }
}
Console.WriteLine($"{found} found, {slots} default methods checked, {skipped} generic types skipped");

static IEnumerable<string> Parameters(MethodInfo method) => method.GetParameters().Select(parameter => parameter.ParameterType.ToString());

static Type? Close(Type type)
{
    if (!type.IsGenericTypeDefinition)
    {
        return type;
    }

    try
    {
        return type.MakeGenericType([.. type.GetGenericArguments().Select(argument =>
            argument.GenericParameterAttributes.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint) ? typeof(int)
            : argument.GetGenericParameterConstraints().FirstOrDefault(constraint => !constraint.ContainsGenericParameters) ?? typeof(object))]);
    }
    catch (ArgumentException)
    {
        return null;
    }
}
