#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:package Microsoft.CodeAnalysis.CSharp@5.9.0

// Lists code that compiles and still differs from Java:
// a decimal cast straight to a small integer type, Math.Round, a method that calls itself where Java calls super or the outer
// instance, collections compared by reference, a type test that is never true, strings in the order of the culture, an inner
// class that uses a field where Java captured the local variable of that name, a dictionary read with [key] by code that is ready
// for null, an iterator that moves on twice for one element, an end passed where .NET expects a length, a text that shows the name
// of a collection's type and not what is in it, and JDK stand-ins that ignore what they are asked.
//
// usage: dotnet tools/port/find-silent-defects.cs <built C# checkout> [project]...      the libraries by default

using System.Reflection.PortableExecutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

if (args.Length == 0) throw Usage();
string root = Path.GetFullPath(args[0]);
string[] libraries = ["Lucene", "Lucene.Analysis", "Lucene.Codecs", "Lucene.Facet", "Lucene.Grouping", "Lucene.Highlighter", "Lucene.Join", "Lucene.Memory", "Lucene.Misc", "Lucene.Queries", "Lucene.QueryParser", "Lucene.Suggest"];
CSharpParseOptions parse = new(LanguageVersion.Preview);
string framework = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
string aspNet = framework.Replace("Microsoft.NETCore.App", "Microsoft.AspNetCore.App");
Dictionary<string, string> references = new(StringComparer.OrdinalIgnoreCase);
foreach (string dll in Directory.GetDirectories(root).Select(p => Path.Combine(p, "bin", "Release", "net11.0")).Prepend(aspNet).Prepend(framework)
    .Where(Directory.Exists).SelectMany(p => Directory.GetFiles(p, "*.dll")).Where(IsManaged))
    references.TryAdd(Path.GetFileNameWithoutExtension(dll), dll);

int found = 0;
Dictionary<string, List<string>> calls = [];
foreach (string library in args.Length > 1 ? args[1..] : [.. libraries, "Lucene.TestFramework"])
{
    SyntaxTree[] trees = Parse(library);
    var others = references.Where(x => !x.Key.Equals(library, StringComparison.OrdinalIgnoreCase)).Select(x => MetadataReference.CreateFromFile(x.Value));
    CSharpCompilation compilation = CSharpCompilation.Create(library, trees, others, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, metadataImportOptions: MetadataImportOptions.All));
    foreach (SyntaxTree tree in trees)
    {
        SemanticModel model = compilation.GetSemanticModel(tree);
        foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
        {
            foreach (ExpressionSyntax part in Printed(node, model))
            {
                ITypeSymbol? partType = model.GetTypeInfo(part).Type;
                if (PrintsItsType(partType)) Report("prints the name of its type, Java the content: JavaText.Format", part);
                else if (InToString(node) && Unwrap(partType)?.SpecialType is SpecialType.System_Single or SpecialType.System_Double) Report("formats float/double in .NET culture and drops .0: JavaText.Format", part);
            }
            if (node is CastExpressionSyntax cast && IsSmallInteger(model.GetTypeInfo(cast.Type).Type) && !model.GetConstantValue(cast.Expression).HasValue)
            {
                ITypeSymbol? from = Unwrap(model.GetTypeInfo(cast.Expression).Type);
                if (from is null or IErrorTypeSymbol) Report("cast of an unknown type", cast);
                else if (from.SpecialType is SpecialType.System_Single or SpecialType.System_Double) Report("clamps, Java wraps: cast to int first", cast);
            }
            else if (node is InvocationExpressionSyntax call && CalledName(call) is { } name)
            {
                if (CallsItself(call, model)) Report("only calls itself: base or the outer instance", call);
                if (ComparesReferences(call, name, model)) Report("compares references, Java the content: Objects.Equals or Objects.Hash", call);
                if (name is "Sort" or "Order" or "OrderBy" or "OrderByDescending" or "ThenBy" && model.GetSymbolInfo(call).Symbol is IMethodSymbol sort && SortsStrings(sort)) Report("orders by culture: StringComparer.Ordinal", call);
                if (MovesTwice(call, name)) Report("moves on once more after MoveNext(): Current", call);
                if (TakesEndForLength(call, name, model)) Report("Java passes the end, .NET expects the length", call);
                if (name == "Round" && model.GetSymbolInfo(call).Symbol?.ContainingType.ToString() is "System.Math" or "System.MathF") Report("rounds halves to even: MathUtils.Round", call);
                Called(library, name, call);
            }
            else if (node is ElementAccessExpressionSyntax read && ExpectsNull(read, model)) Report("throws when the key is missing, Java gives null: GetValueOrDefault", read);
            else if (TestedType(node) is { } tested && model.GetTypeInfo(tested).Type is INamedTypeSymbol { IsGenericType: true } generic
                && generic.TypeParameters.Zip(generic.TypeArguments).Any(p => p.First.Variance == VarianceKind.None && p.Second.SpecialType == SpecialType.System_Object))
                Report("true only for <object> itself, where Java's <?> is any type: a base type without arguments", node);
            else if (node is ObjectCreationExpressionSyntax { Type: SimpleNameSyntax type } creation)
            {
                Called(library, "new " + type.Identifier.Text, node);
                if (model.GetSymbolInfo(creation).Symbol is IMethodSymbol constructor && IsSortedByString(constructor)) Report("orders by culture: StringComparer.Ordinal", creation);
                foreach (MemberAccessExpressionSyntax field in FieldsForLocals(creation, model)) Report($"a field, where {creation.Type} at line {creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1} could take the local of that name", field);
            }
        }
    }
}

foreach (BaseMethodDeclarationSyntax method in Parse("Lucene.Support").SelectMany(t => t.GetRoot().DescendantNodes()).OfType<BaseMethodDeclarationSyntax>())
{
    if (((SyntaxNode?)method.Body ?? method.ExpressionBody) is not { } body) continue;
    string type = (method.Parent as BaseTypeDeclarationSyntax)?.Identifier.Text ?? "";
    string name = method is MethodDeclarationSyntax m ? m.Identifier.Text : "new " + type;
    bool throwsOnly = body.DescendantNodes().Any(n => n is ThrowStatementSyntax or ThrowExpressionSyntax) && (method.Body?.Statements.Count ?? 1) == 1;
    if (throwsOnly || !calls.TryGetValue(name, out List<string>? callers) || callers.All(c => c.StartsWith("Lucene.TestFramework"))) continue;
    HashSet<string> used = [.. Names(body), .. method is ConstructorDeclarationSyntax { Initializer: { } initializer } ? Names(initializer) : []];
    string ignored = string.Join(", ", method.ParameterList.Parameters.Select(p => p.Identifier.Text).Where(p => !used.Contains(p)));
    ExpressionSyntax? answer = method.ExpressionBody?.Expression ?? (method.Body is { Statements: [ReturnStatementSyntax only] } ? only.Expression : null);
    if (ignored != "") Report($"stand-in ignores {ignored}, called at {callers[0]}", method, $"{type}.{name}");
    else if (method.Body is { Statements.Count: 0 } && method is MethodDeclarationSyntax) Report($"stand-in does nothing, called at {callers[0]}", method, $"{type}.{name}");
    else if (answer is LiteralExpressionSyntax) Report($"stand-in always answers {answer}, called at {callers[0]}", method, $"{type}.{name}");
}
Console.WriteLine($"{found} places to read");

SyntaxTree[] Parse(string project) => [.. Directory.GetFiles(Path.Combine(root, project), "*.cs", SearchOption.AllDirectories)
    .Where(f => !f.Contains(@"\bin\") && (!f.Contains(@"\obj\") || f.EndsWith(@"Release\net11.0\" + project + ".GlobalUsings.g.cs")))
    .Order(StringComparer.Ordinal).AsParallel().AsOrdered().Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), parse, f))];

void Called(string library, string name, SyntaxNode node)
{
    if (!calls.TryGetValue(name, out List<string>? list)) calls[name] = list = [];
    list.Add(At(node));
}

void Report(string what, SyntaxNode node, string? text = null)
{
    found++;
    Console.WriteLine($"{At(node)}: {what}: {text ?? node.ToString()}");
}

string At(SyntaxNode node) => $"{Path.GetRelativePath(root, node.SyntaxTree.FilePath)}:{node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}";

static IEnumerable<string> Names(SyntaxNode node) => node.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.Text);

static string? CalledName(InvocationExpressionSyntax call) => call.Expression switch
{
    MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
    MemberBindingExpressionSyntax binding => binding.Name.Identifier.Text,
    SimpleNameSyntax simple => simple.Identifier.Text,
    _ => null,
};

static bool CallsItself(InvocationExpressionSyntax call, SemanticModel model)
{
    if (call.Expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax })) return false;
    SyntaxNode? owner = call.Ancestors().FirstOrDefault(n => n is MethodDeclarationSyntax or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
    return owner is MethodDeclarationSyntax method
        && ((SyntaxNode?)method.ExpressionBody ?? method.Body?.Statements[0]) is { } first and not (IfStatementSyntax or ForStatementSyntax or WhileStatementSyntax) && first.Contains(call)
        && call.ArgumentList.Arguments.Select(a => a.ToString()).SequenceEqual(method.ParameterList.Parameters.Select(p => p.Identifier.Text))
        && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(call).Symbol, model.GetDeclaredSymbol(method));
}

static bool MovesTwice(InvocationExpressionSyntax call, string name)
{
    if (name != "Next" || call.Expression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax iterator }) return false;
    string moved = iterator.Identifier.Text + ".MoveNext()";
    return call.Ancestors().Any(n => n is WhileStatementSyntax loop && loop.Condition.ToString() == moved || n is ForStatementSyntax { Condition: { } condition } && condition.ToString() == moved);
}

static bool TakesEndForLength(InvocationExpressionSyntax call, string name, SemanticModel model)
{
    SeparatedSyntaxList<ArgumentSyntax> arguments = call.ArgumentList.Arguments;
    if (arguments.Count != (name switch { "Substring" => 2, "Append" => 3, _ => -1 }) || model.GetSymbolInfo(call).Symbol?.ContainingType.ToString() is not ("string" or "System.Text.StringBuilder")) return false;
    // s.Substring(1, s.Length - 1): a length, but of what begins at 0
    if (arguments[^2].ToString() != "0" && call.Expression is MemberAccessExpressionSyntax { Expression: { } text } && arguments[^1].ToString().StartsWith(text + ".Length", StringComparison.Ordinal)) return true;
    return arguments[^2].ToString() != "0" && arguments[^1].Expression is IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax
        && arguments[^1].ToString().Split('.')[^1] is { } last && (last.StartsWith("end", StringComparison.OrdinalIgnoreCase) || last.Contains("End") || last.Contains("Limit"));
}

static bool ExpectsNull(ElementAccessExpressionSyntax read, SemanticModel model)
{
    if (model.GetTypeInfo(read.Expression).Type is not { } type || !type.AllInterfaces.Append(type).Any(i => i.Name is "IDictionary" or "IReadOnlyDictionary")) return false;
    SyntaxNode value = read;
    while (value.Parent is ParenthesizedExpressionSyntax or CastExpressionSyntax) value = value.Parent;
    if (value.Parent is AssignmentExpressionSyntax written && written.Left == value) return false;
    if (TestedForNull(value)) return true;
    string? variable = value.Parent switch
    {
        EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declared } => declared.Identifier.Text,
        AssignmentExpressionSyntax { Left: IdentifierNameSyntax assigned } => assigned.Identifier.Text,
        _ => null,
    };
    return variable != null && read.Ancestors().OfType<BlockSyntax>().FirstOrDefault() is { } block && block.DescendantNodes().OfType<IdentifierNameSyntax>()
        .Any(n => n.Identifier.Text == variable && n.SpanStart > read.SpanStart && TestedForNull(n));
}

static bool TestedForNull(SyntaxNode value) => value.Parent switch
{
    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression } test => (test.Left == value ? test.Right : test.Left).IsKind(SyntaxKind.NullLiteralExpression),
    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression } test => test.Left == value,
    IsPatternExpressionSyntax test => test.Pattern.ToString() is "null" or "not null" or "{ }",
    ConditionalAccessExpressionSyntax test => test.Expression == value,
    _ => false,
};

// An anonymous class of the Java is called Anonymous... here, and reaches its outer instance as pclass.
static IEnumerable<MemberAccessExpressionSyntax> FieldsForLocals(ObjectCreationExpressionSyntax creation, SemanticModel model)
{
    if (creation.Ancestors().FirstOrDefault(n => n is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax) is not { } owner
        || model.GetTypeInfo(creation).Type is not INamedTypeSymbol { DeclaringSyntaxReferences: [var declared, ..] } created || !created.Name.StartsWith("Anonymous")) return [];
    HashSet<string> locals = [.. owner.DescendantNodes().OfType<VariableDeclaratorSyntax>().Select(v => v.Identifier.Text), .. owner.DescendantNodes().OfType<ParameterSyntax>().Select(p => p.Identifier.Text)];
    SyntaxNode type = declared.GetSyntax();
    return type.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
        .Where(m => m.Expression is IdentifierNameSyntax { Identifier.Text: "pclass" } or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name.Identifier.Text: "pclass" })
        .Where(m => locals.Contains(m.Name.Identifier.Text) && m.Ancestors().OfType<TypeDeclarationSyntax>().First() == type)
        .DistinctBy(m => m.Name.Identifier.Text);
}

static bool ComparesReferences(InvocationExpressionSyntax call, string name, SemanticModel model)
{
    if (name is not ("Equals" or "GetHashCode") || model.GetSymbolInfo(call).Symbol is not IMethodSymbol method) return false;
    if (method.IsStatic) return method.Parameters.All(p => p.Type.SpecialType == SpecialType.System_Object) && call.ArgumentList.Arguments.Any(a => IsPlainCollection(model.GetTypeInfo(a.Expression).Type));
    ExpressionSyntax? receiver = call.Expression is MemberAccessExpressionSyntax member ? member.Expression : call.Ancestors().OfType<ConditionalAccessExpressionSyntax>().FirstOrDefault()?.Expression;
    return method.ContainingType.SpecialType == SpecialType.System_Object && receiver != null && IsPlainCollection(model.GetTypeInfo(receiver).Type);
}

static bool IsPlainCollection(ITypeSymbol? type)
{
    if (type is not INamedTypeSymbol { SpecialType: not SpecialType.System_String } || !type.AllInterfaces.Append(type).Any(i => i.SpecialType == SpecialType.System_Collections_IEnumerable)) return false;
    for (ITypeSymbol? t = type; t is { SpecialType: not SpecialType.System_Object }; t = t.BaseType) if (t.GetMembers("Equals").OfType<IMethodSymbol>().Any(m => m.IsOverride)) return false;
    return true;
}

// what becomes a part of a text: added to one, in an interpolation, appended, or through the ToString of object
static IEnumerable<ExpressionSyntax> Printed(SyntaxNode node, SemanticModel model) => node switch
{
    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } sum when model.GetTypeInfo(sum).Type?.SpecialType == SpecialType.System_String => [sum.Left, sum.Right],
    InterpolationSyntax hole => [hole.Expression],
    InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "ToString" } member, ArgumentList.Arguments.Count: 0 } call
        when model.GetSymbolInfo(call).Symbol?.ContainingType.SpecialType == SpecialType.System_Object => [member.Expression],
    InvocationExpressionSyntax { ArgumentList.Arguments: [var only] } call
        when model.GetSymbolInfo(call).Symbol is IMethodSymbol { Name: "Append", Parameters: [{ Type.SpecialType: SpecialType.System_Object or SpecialType.System_Single or SpecialType.System_Double }] } => [only.Expression],
    InvocationExpressionSyntax { ArgumentList.Arguments: [var only] } call
        when model.GetSymbolInfo(call).Symbol is IMethodSymbol { Name: "ToString" or "ValueOf", Parameters: [{ Type.SpecialType: SpecialType.System_Object }] } => [only.Expression],
    _ => [],
};

static bool InToString(SyntaxNode node) => node.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Identifier.Text == "ToString";

static bool PrintsItsType(ITypeSymbol? type)
{
    if (type is not INamedTypeSymbol { SpecialType: SpecialType.None } || type.ToString() != "System.Threading.Thread" && !type.AllInterfaces.Append(type).OfType<INamedTypeSymbol>()
        .Any(i => i.OriginalDefinition.SpecialType is SpecialType.System_Collections_Generic_ICollection_T or SpecialType.System_Collections_Generic_IReadOnlyCollection_T)) return false;
    for (ITypeSymbol? t = type; t is { SpecialType: not SpecialType.System_Object }; t = t.BaseType) if (t.GetMembers("ToString").OfType<IMethodSymbol>().Any(m => m.IsOverride && m.Parameters.Length == 0)) return false;
    return true;
}

static TypeSyntax? TestedType(SyntaxNode node) => node switch
{
    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression or (int)SyntaxKind.AsExpression, Right: TypeSyntax type } => type,
    DeclarationPatternSyntax pattern => pattern.Type,
    RecursivePatternSyntax pattern => pattern.Type,
    TypePatternSyntax pattern => pattern.Type,
    ConstantPatternSyntax { Expression: TypeSyntax type } => type,
    _ => null,
};

// our stand-ins for the JDK order strings as Java does
static bool SortsStrings(IMethodSymbol method) => method.ContainingAssembly.Name != "Lucene.Support" && method.TypeArguments.Concat(method.ReceiverType is INamedTypeSymbol receiver ? receiver.TypeArguments : []).LastOrDefault()?.SpecialType == SpecialType.System_String && !HasComparer(method);

static bool IsSortedByString(IMethodSymbol constructor)
{
    for (INamedTypeSymbol? t = constructor.ContainingType; t != null; t = t.BaseType)
        if (t.ContainingAssembly.Name == "Lucene.Support") return false;
        else if (t.Name is "SortedSet" or "SortedDictionary" or "SortedList") return t.TypeArguments[0].SpecialType == SpecialType.System_String && !HasComparer(constructor);
    return false;
}

static bool HasComparer(IMethodSymbol method) => method.Parameters.Any(p => p.Type.Name.Contains("Compar"));

static ITypeSymbol? Unwrap(ITypeSymbol? type) => type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;

static bool IsSmallInteger(ITypeSymbol? type) => Unwrap(type)?.SpecialType is SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Char;

static bool IsManaged(string dll)
{
    using PEReader reader = new(File.OpenRead(dll));
    try { return reader.HasMetadata; } catch (BadImageFormatException) { return false; }
}
