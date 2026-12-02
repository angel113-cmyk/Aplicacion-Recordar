using Suelta.Core.Dominio;
using Suelta.Core.Parser;

namespace Suelta.App.Servicios;

/// <summary>Guarda en el teléfono las palabras que la persona enseñó al cambiar el tema de un recordatorio.</summary>
public static class CategoriasAprendidas
{
    private const string Clave = "categorias_aprendidas";

    public static void Cargar()
    {
        ParserLocal.Aprendidas.Clear();
        foreach (var par in Preferences.Get(Clave, "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var partes = par.Split('=');
            if (partes.Length == 2 && int.TryParse(partes[1], out var c) && Enum.IsDefined((Categoria)c))
                ParserLocal.Aprendidas[partes[0]] = (Categoria)c;
        }
    }

    public static void Aprender(string titulo, Categoria categoria)
    {
        ParserLocal.Aprender(titulo, categoria);
        Preferences.Set(Clave, string.Join(';', ParserLocal.Aprendidas.Select(p => $"{p.Key}={(int)p.Value}")));
    }
}
