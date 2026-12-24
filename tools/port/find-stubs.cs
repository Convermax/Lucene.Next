#!/usr/bin/env dotnet
#:include shared/Tool.cs

// Lists the members that only throw NotImplementedException and that a library can call, with the callers.
//
// usage: dotnet tools/port/find-stubs.cs <Lucene.Support.dll> <library.dll>...

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

if (args.Length < 2) throw Usage();
var stubs = new HashSet<string>();
var calls = new SortedDictionary<string, SortedSet<string>>();
foreach (var path in args) Read(path, (reader, method, name, il) =>
{
    if (il.Length <= 12 && Tokens(il, 0x73).Any(token => Name(reader, token).StartsWith("System.NotImplementedException."))) stubs.Add(name);
});
foreach (var path in args.Skip(1)) Read(path, (reader, method, name, il) =>
{
    foreach (var token in Tokens(il, 0x28).Concat(Tokens(il, 0x6F)).Concat(Tokens(il, 0x73)))
    {
        var target = Name(reader, token);
        if (!stubs.Contains(target)) continue;
        if (!calls.TryGetValue(target, out var callers)) calls[target] = callers = [];
        callers.Add(name);
    }
});
foreach (var (stub, callers) in calls) Console.WriteLine($"{stub}\n    {string.Join("\n    ", callers)}");
Console.WriteLine($"{stubs.Count} stubs, {calls.Count} of them called by {string.Join(", ", args.Skip(1).Select(Path.GetFileName))}");

static void Read(string path, Action<MetadataReader, MethodDefinition, string, byte[]> visit)
{
    using var pe = new PEReader(File.OpenRead(path));
    var reader = pe.GetMetadataReader();
    foreach (var handle in reader.MethodDefinitions)
    {
        var method = reader.GetMethodDefinition(handle);
        if (method.RelativeVirtualAddress != 0) visit(reader, method, Name(reader, handle), pe.GetMethodBody(method.RelativeVirtualAddress).GetILBytes()!);
    }
}

// Scans for the opcode byte followed by a method token; a false match cannot name a stub by accident.
static IEnumerable<EntityHandle> Tokens(byte[] il, byte opcode)
{
    for (var i = 0; i + 5 <= il.Length; i++)
    {
        if (il[i] == opcode && il[i + 4] is 0x06 or 0x0A or 0x2B && il[i] == opcode) yield return MetadataTokens.EntityHandle(BitConverter.ToInt32(il, i + 1));
    }
}

static string Name(MetadataReader reader, EntityHandle handle)
{
    try
    {
        switch (handle.Kind)
        {
            case HandleKind.MethodDefinition:
                var method = reader.GetMethodDefinition((MethodDefinitionHandle)handle);
                return $"{TypeName(reader, method.GetDeclaringType())}.{reader.GetString(method.Name)}({Parameters(reader, method.Signature)})";
            case HandleKind.MemberReference:
                var member = reader.GetMemberReference((MemberReferenceHandle)handle);
                return $"{TypeName(reader, member.Parent)}.{reader.GetString(member.Name)}({Parameters(reader, member.Signature)})";
            case HandleKind.MethodSpecification:
                return Name(reader, reader.GetMethodSpecification((MethodSpecificationHandle)handle).Method);
        }
    }
    catch (BadImageFormatException)
    {
    }

    return "";
}

static string Parameters(MetadataReader reader, BlobHandle signature)
{
    var blob = reader.GetBlobReader(signature);
    if (blob.ReadSignatureHeader().Kind != SignatureKind.Method) return "";
    blob.Reset();
    var decoded = new SignatureDecoder<string, object?>(new Names(), reader, null).DecodeMethodSignature(ref blob);
    return string.Join(", ", decoded.ParameterTypes);
}

static string TypeName(MetadataReader reader, EntityHandle handle)
{
    switch (handle.Kind)
    {
        case HandleKind.TypeDefinition:
            var type = reader.GetTypeDefinition((TypeDefinitionHandle)handle);
            var outer = type.GetDeclaringType();
            return outer.IsNil ? $"{reader.GetString(type.Namespace)}.{reader.GetString(type.Name)}" : $"{TypeName(reader, outer)}+{reader.GetString(type.Name)}";
        case HandleKind.TypeReference:
            var reference = reader.GetTypeReference((TypeReferenceHandle)handle);
            return reference.ResolutionScope.Kind == HandleKind.TypeReference
                ? $"{TypeName(reader, reference.ResolutionScope)}+{reader.GetString(reference.Name)}"
                : $"{reader.GetString(reference.Namespace)}.{reader.GetString(reference.Name)}";
        case HandleKind.TypeSpecification:
            var blob = reader.GetBlobReader(reader.GetTypeSpecification((TypeSpecificationHandle)handle).Signature);
            if (blob.ReadByte() != 0x15) return "";
            blob.ReadByte();
            return TypeName(reader, blob.ReadTypeHandle());
        default:
            return "";
    }
}

sealed class Names : ISignatureTypeProvider<string, object?>
{
    public string GetArrayType(string element, ArrayShape shape) => $"{element}[{new string(',', shape.Rank - 1)}]";
    public string GetByReferenceType(string element) => $"ref {element}";
    public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr";
    public string GetGenericInstantiation(string type, System.Collections.Immutable.ImmutableArray<string> arguments) => $"{type}<{string.Join(", ", arguments)}>";
    public string GetGenericMethodParameter(object? context, int index) => $"!!{index}";
    public string GetGenericTypeParameter(object? context, int index) => $"!{index}";
    public string GetModifiedType(string modifier, string unmodified, bool isRequired) => unmodified;
    public string GetPinnedType(string element) => element;
    public string GetPointerType(string element) => $"{element}*";
    public string GetPrimitiveType(PrimitiveTypeCode code) => code.ToString();
    public string GetSZArrayType(string element) => $"{element}[]";
    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte kind) => reader.GetString(reader.GetTypeDefinition(handle).Name);
    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte kind) => reader.GetString(reader.GetTypeReference(handle).Name);
    public string GetTypeFromSpecification(MetadataReader reader, object? context, TypeSpecificationHandle handle, byte kind) => reader.GetTypeSpecification(handle).DecodeSignature(this, context);
}
