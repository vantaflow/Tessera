namespace Kalyxo.Tessera.Core.Tests;

/// <summary>
/// Caractères qu'un nom de fichier ne doit jamais garder, écrits en dur :
/// la liste est la même sur tout système et n'est jamais lue depuis le code testé.
/// </summary>
internal static class CaracteresDeReference
{
    public const string Interdits = "<>:\"/\\|?*";

    public static List<char> InterditsEtControles()
    {
        var caracteres = Interdits.ToList();
        caracteres.AddRange(Enumerable.Range(0, 32).Select(code => (char)code));
        caracteres.Add((char)127);
        return caracteres;
    }
}
