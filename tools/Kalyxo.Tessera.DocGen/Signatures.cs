using System.Reflection;
using System.Runtime.CompilerServices;

namespace Kalyxo.Tessera.DocGen;

/// <summary>
/// Écrit la signature d'un membre comme elle s'écrit en C#.
/// </summary>
internal static class Signatures
{
    private static readonly Dictionary<Type, string> Keywords = new()
    {
        [typeof(void)] = "void", [typeof(string)] = "string", [typeof(bool)] = "bool", [typeof(int)] = "int",
        [typeof(long)] = "long", [typeof(decimal)] = "decimal", [typeof(double)] = "double", [typeof(float)] = "float",
        [typeof(byte)] = "byte", [typeof(char)] = "char", [typeof(object)] = "object", [typeof(short)] = "short",
        [typeof(uint)] = "uint", [typeof(ulong)] = "ulong",
    };

    public static string Of(MethodInfo method)
    {
        var generics = method.IsGenericMethodDefinition
            ? "<" + string.Join(", ", method.GetGenericArguments().Select(a => a.Name)) + ">"
            : "";
        var isExtension = method.IsDefined(typeof(ExtensionAttribute), inherit: false);
        var parameters = method.GetParameters().Select((p, index) => (isExtension && index == 0 ? "this " : "") + Parameter(p));

        return $"{TypeName(method.ReturnType)} {method.Name}{generics}({string.Join(", ", parameters)})";
    }

    public static string Of(PropertyInfo property)
    {
        var accessors = (property.GetMethod?.IsPublic == true ? "get; " : "") + (property.SetMethod?.IsPublic == true ? "set; " : "");
        return $"{TypeName(property.PropertyType)} {property.Name} {{ {accessors}}}";
    }

    public static string Of(FieldInfo field)
    {
        var kind = "";
        if (field.IsLiteral)
            kind = "const ";
        else if (field.IsInitOnly)
            kind = "readonly ";

        return $"{kind}{TypeName(field.FieldType)} {field.Name}";
    }

    public static string TypeName(Type type)
    {
        if (type.IsByRef)
            return TypeName(type.GetElementType()!);

        if (type.IsArray)
            return TypeName(type.GetElementType()!) + "[]";

        if (Keywords.TryGetValue(type, out var keyword))
            return keyword;

        if (Nullable.GetUnderlyingType(type) is { } underlying)
            return TypeName(underlying) + "?";

        if (!type.IsGenericType)
            return type.Name;

        var arguments = type.GetGenericArguments().Select(TypeName).ToList();
        if (type.FullName?.StartsWith("System.ValueTuple`", StringComparison.Ordinal) == true)
            return "(" + string.Join(", ", arguments) + ")";

        return type.Name.Substring(0, type.Name.IndexOf('`')) + "<" + string.Join(", ", arguments) + ">";
    }

    private static string Parameter(ParameterInfo parameter)
    {
        var modifier = "";
        if (parameter.IsOut)
            modifier = "out ";
        else if (parameter.ParameterType.IsByRef)
            modifier = "ref ";

        var isParams = parameter.IsDefined(typeof(ParamArrayAttribute), inherit: false) ? "params " : "";
        var text = $"{isParams}{modifier}{TypeName(parameter.ParameterType)} {parameter.Name}";

        return parameter.HasDefaultValue ? text + " = " + DefaultValue(parameter.DefaultValue) : text;
    }

    private static string DefaultValue(object? value)
    {
        return value switch
        {
            null => "null",
            string text => "\"" + text + "\"",
            bool flag => flag ? "true" : "false",
            char character => "'" + character + "'",
            Enum enumValue => enumValue.GetType().Name + "." + enumValue,
            IFormattable number => number.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };
    }
}
