using System.Reflection;
using System.Text;

namespace Kalyxo.Tessera.DocGen;

/// <summary>
/// Calcule l'identifiant qu'un membre porte dans le fichier XML de documentation du compilateur
/// (par exemple « M:Espace.Type.Methode(System.String) »).
/// </summary>
internal static class DocIds
{
    public static string OfType(Type type)
    {
        return "T:" + TypeName(type.IsGenericType ? type.GetGenericTypeDefinition() : type, declaration: true);
    }

    public static string OfMethod(MethodInfo method)
    {
        var id = new StringBuilder("M:");
        id.Append(TypeName(method.DeclaringType!, declaration: true)).Append('.').Append(method.Name);

        if (method.IsGenericMethodDefinition)
            id.Append("``").Append(method.GetGenericArguments().Length);

        var parameters = method.GetParameters();
        if (parameters.Length > 0)
            id.Append('(').Append(string.Join(",", parameters.Select(p => TypeName(p.ParameterType, declaration: false)))).Append(')');

        return id.ToString();
    }

    public static string OfProperty(PropertyInfo property)
    {
        return "P:" + TypeName(property.DeclaringType!, declaration: true) + "." + property.Name;
    }

    public static string OfField(FieldInfo field)
    {
        return "F:" + TypeName(field.DeclaringType!, declaration: true) + "." + field.Name;
    }

    private static string TypeName(Type type, bool declaration)
    {
        if (type.IsByRef)
            return TypeName(type.GetElementType()!, declaration) + "@";

        if (type.IsArray)
            return TypeName(type.GetElementType()!, declaration) + "[" + new string(',', type.GetArrayRank() - 1) + "]";

        if (type.IsGenericParameter)
            return (type.DeclaringMethod != null ? "``" : "`") + type.GenericParameterPosition;

        string name;
        if (type.IsNested)
            name = TypeName(type.DeclaringType!, declaration: true) + "." + type.Name;
        else if (type.Namespace is { Length: > 0 })
            name = type.Namespace + "." + type.Name;
        else
            name = type.Name;

        if (!type.IsGenericType)
            return name;

        // Déclaration : « Type`1 ». Usage dans une signature : « Type{argument} ».
        if (declaration)
            return name;

        var tick = name.IndexOf('`');
        var bare = tick >= 0 ? name.Substring(0, tick) : name;
        return bare + "{" + string.Join(",", type.GetGenericArguments().Select(a => TypeName(a, declaration: false))) + "}";
    }
}
