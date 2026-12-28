using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;

namespace VerdictTrail.Tests;

/// <summary>Finds what a compiled program calls, so a name, an alias or a space in the source changes nothing.</summary>
internal static partial class CompiledCalls
{
    private const BindingFlags Everything =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!).ToDictionary(code => code.Value);

    /// <summary>The methods that open or copy a file by its path, as "Type.Method", once for each call.</summary>
    public static string[] FileReadsIn(Assembly assembly) => CallersOf(assembly, IsFileRead);

    public static bool ReadsALink(MethodBase called) => called.Name is "get_LinkTarget" or "ResolveLinkTarget";

    public static string[] CallersOf(Assembly assembly, Func<MethodBase, bool> isWanted) =>
    [
        .. from type in assembly.GetTypes()
           from method in type.GetMethods(Everything).Cast<MethodBase>().Concat(type.GetConstructors(Everything))
           from called in CalledBy(method)
           where isWanted(called)
           select NameOf(method) into name
           orderby name
           select name,
    ];

    /// <summary>
    /// The methods that call every one of the wanted ones. A lambda is a method of its own, reported with the name of the one it is in.
    /// </summary>
    public static string[] CallersOfAll(Assembly assembly, params Func<MethodBase, bool>[] wanted) =>
    [
        .. from type in assembly.GetTypes()
           from method in type.GetMethods(Everything)
           let called = CalledBy(method).ToArray()
           where wanted.All(isWanted => called.Any(isWanted))
           select NameOf(method) into name
           orderby name
           select name,
    ];

    private static bool IsFileRead(MethodBase called) => called.DeclaringType?.FullName switch
    {
        "System.IO.File" => called.Name.StartsWith("Read", StringComparison.Ordinal)
            || called.Name.StartsWith("Open", StringComparison.Ordinal) || called.Name == "Copy",
        "System.IO.FileInfo" => called.Name.StartsWith("Open", StringComparison.Ordinal) || called.Name == "CopyTo",
        "System.IO.FileStream" => called.IsConstructor,
        "System.IO.StreamReader" => called.IsConstructor && called.GetParameters()[0].ParameterType == typeof(string),
        _ => false,
    };

    private static IEnumerable<MethodBase> CalledBy(MethodBase method)
    {
        if (method.GetMethodBody()?.GetILAsByteArray() is not { } code) yield break;
        var typeArguments = method.DeclaringType!.IsGenericType ? method.DeclaringType.GetGenericArguments() : null;
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        for (var at = 0; at < code.Length;)
        {
            var value = code[at] == 0xFE ? (short)(0xFE00 | code[at + 1]) : code[at];
            var operation = Codes[value];
            at += operation.Size;
            if (operation.OperandType == OperandType.InlineMethod)
            {
                yield return method.Module.ResolveMethod(BitConverter.ToInt32(code, at), typeArguments, methodArguments)!;
            }

            at += operation.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(code, at)),
                _ => 4,
            };
        }
    }

    // The compiler moves lambdas and async methods to types and methods of its own, named after the one in the source.
    private static string NameOf(MethodBase method)
    {
        var type = method.DeclaringType!;
        var name = SourceName().Match(method.Name) is { Success: true } inMethod ? inMethod.Groups[1].Value : method.Name;
        while (type.DeclaringType is { } outer)
        {
            if (SourceName().Match(type.Name) is { Success: true } inType) name = inType.Groups[1].Value;
            else if (!type.Name.StartsWith('<')) break;
            type = outer;
        }

        return $"{type.Name}.{name}";
    }

    [GeneratedRegex(@"^<+(\w+)>")]
    private static partial Regex SourceName();
}
