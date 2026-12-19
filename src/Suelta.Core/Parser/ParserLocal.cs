using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Suelta.Core.Dominio;

namespace Suelta.Core.Parser;

/// <summary>
/// Interpreta una frase en español de Perú y saca qué, cuándo, hora, repetición,
/// monto y categoría (HT-04). Nunca inventa una fecha: si falta, lo avisa en Faltan.
/// </summary>
public static class ParserLocal
{
    private const RegexOptions Opc = RegexOptions.CultureInvariant;

    private const string Meses = "enero|febrero|marzo|abril|mayo|junio|julio|agosto|septiembre|setiembre|octubre|noviembre|diciembre";
    private const string Dias = "lunes|martes|miercoles|jueves|viernes|sabado|domingo";
    private const string Momento = "ma[ñn]ana|tarde|noche";

    private static readonly Regex RxMontoSoles = new(@"(?:\bde\s+)?\b(?<n>\d+(?:[.,]\d+)?)\s*soles?\b(?:\s+de\b)?", Opc);
    private static readonly Regex RxMontoSimbolo = new(@"\bs/\.?\s*(?<n>\d+(?:[.,]\d+)?)(?:\s+de\b)?", Opc);

    private static readonly Regex RxHoraALas = new(
        @"\ba\s+(?:las?|la)\s+(?<h>\d{1,2}|una)(?::(?<m>\d{2}))?(?:\s*(?<ap>am|pm|a\.m\.|p\.m\.)(?![\p{L}\d])|\s+de\s+la\s+(?<per>" + Momento + @"|madrugada)\b)?", Opc);
    private static readonly Regex RxHoraAmPm = new(@"\b(?<h>\d{1,2})(?::(?<m>\d{2}))?\s*(?<ap>am|pm|a\.m\.|p\.m\.)(?![\p{L}\d])", Opc);
    private static readonly Regex RxHoraDeLa = new(@"\b(?<h>\d{1,2})(?::(?<m>\d{2}))?\s+de\s+la\s+(?<per>" + Momento + @"|madrugada)\b", Opc);
    private static readonly Regex RxTemprano = new(@"\btemprano\b", Opc);
    private static readonly Regex RxCadaMomento = new(@"\b(?:cada|todas\s+las)\s+(?<per>" + Momento + @")s?\b", Opc);
    private static readonly Regex RxHora24 = new(@"\b(?<h>[01]?\d|2[0-3]):(?<m>[0-5]\d)\b", Opc);
    private static readonly Regex RxMediodia = new(@"\b(?:al\s+)?mediodia\b", Opc);
    private static readonly Regex RxEstaMomento = new(@"\besta\s+(?<per>" + Momento + @")\b", Opc);
    private static readonly Regex RxEnMomento = new(@"\b(?:en|por|de)\s+la\s+(?<per>" + Momento + @")\b", Opc);

    private static readonly Regex RxDiaria = new(@"\b(?:cada\s+dia|todos\s+los\s+dias|diariamente|diario)\b", Opc);
    private static readonly Regex RxSemanalDia = new(@"\b(?:cada|todos\s+los|todas\s+las)\s+(?<dow>" + Dias + @")s?\b", Opc);
    private static readonly Regex RxSemanal = new(@"\b(?:cada\s+semana|todas\s+las\s+semanas|semanalmente|semanal)\b", Opc);
    private static readonly Regex RxMensual = new(@"\b(?:cada\s+mes|todos\s+los\s+meses|mensualmente|mensual)\b", Opc);
    private static readonly Regex RxAnual = new(@"\b(?:cada\s+a[ñn]o|todos\s+los\s+a[ñn]os|anualmente|anual)\b", Opc);

    private static readonly Regex RxPasadoManana = new(@"\bpasado\s+ma[ñn]ana\b", Opc);
    private static readonly Regex RxManana = new(@"\bma[ñn]ana\b", Opc);
    private static readonly Regex RxHoy = new(@"\bhoy\b", Opc);
    private static readonly Regex RxProximaSemana = new(@"\b(?:la\s+)?(?:proxima|siguiente)\s+semana\b|\bla\s+semana\s+que\s+viene\b", Opc);
    private static readonly Regex RxProximoMes = new(@"\b(?:el\s+)?(?:proximo|siguiente)\s+mes\b|\bel\s+mes\s+que\s+viene\b", Opc);
    private static readonly Regex RxElFinDeSemana = new(@"\b(?:el\s+|este\s+)?fin\s+de\s+semana\b", Opc);
    private static readonly Regex RxDiaMes = new(
        @"\b(?:el\s+)?(?<d>\d{1,2})\s+de\s+(?<mes>" + Meses + @")(?:\s+(?:de|del)\s+(?<a>\d{4}))?\b", Opc);
    private static readonly Regex RxDiaSemana = new(
        @"\b(?:(?:el\s+)?proximo\s+|este\s+|el\s+)?(?<dow>" + Dias + @")s?\b", Opc);
    private static readonly Regex RxDiaNumero = new(@"\b(?:el\s+dia\s+|el\s+|dia\s+)(?<d>\d{1,2})\b", Opc);

    private static readonly Regex RxCumple = new(
        @"\bcumple(?:a[ñn]os)?\s+de\s+(?<pos>(?:mi|tu|su)\s+)?(?<n1>\p{L}+)(?:\s+(?<n2>\p{L}+))?", Opc);
    private static readonly Regex RxEsCumple = new(@"\bcumplea[ñn]os\b|\bcumple\b", Opc);

    private static readonly Regex RxInicioRelleno = new(
        @"^(?:(?:recuerdame|recordarme|avisame|acuerdame)(?:\s+(?:que|de))?|anota(?:me)?|apunta(?:me)?|(?:pon(?:me)?|crea)\s+un\s+recordatorio|tengo\s+que|tengo|debo|hay\s+que|no\s+olvidar|no\s+olvides|para|y|que|es|son|de|del|en|a)(?![\p{L}\d])[\s,;.]*", Opc);
    private static readonly Regex RxFinRelleno = new(@"[\s,;.]+(?:el|la|los|las|de|del|a|al|en|para|y|que)$", Opc);

    private static readonly (Categoria Cat, Regex Rx)[] ReglasCategoria =
    [
        (Categoria.Salud, new Regex(@"\b(?:pastillas?|medicinas?|medicamentos?|doctor|doctora|dentista|vacunas?|veterinari[oa]|medic[oa]|salud|hospital|clinica|terapia|pomada|jarabe|analisis)\b", Opc)),
        (Categoria.Auto, new Regex(@"\b(?:auto|carro|coche|taller|gasolina|mecanico|soat|revision\s+tecnica|llantas?|aceite|moto)\b", Opc)),
        (Categoria.Pagos, new Regex(@"\b(?:pagar|pago|recibo|luz|agua|alquiler|renta|internet|cuota|deuda|factura|mensualidad|tarjeta|telefono)\b", Opc)),
        (Categoria.Compras, new Regex(@"\b(?:comprar|compra|compras|mercado|supermercado|regalo|pan|super|bodega|tienda)\b", Opc)),
        (Categoria.Citas, new Regex(@"\b(?:cita|reunion|entrevista|junta|clase|examen)\b", Opc)),
    ];

    private static readonly Regex RxEnDuracion = new(
        @"\ben\s+(?<n>\d+|una?|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez|quince|veinte|treinta|media)\s+(?<u>horas?|minutos?)\b", Opc);
    private static readonly Regex RxEnDias = new(
        @"\b(?:en|dentro\s+de)\s+(?<n>\d+|una?|dos|tres|cuatro|cinco|seis|siete|diez|quince)\s+(?<u>dias?|semanas?)\b", Opc);
    private static readonly Regex RxFinDeMes = new(@"\b(?:a\s+)?(?:fin(?:es)?|final(?:es)?)\s+(?:de|del)\s+mes\b", Opc);
    private static readonly Regex RxCadaN = new(
        @"\bcada\s+(?<n>\d+|dos|tres|cuatro|cinco|seis|siete|ocho|diez|quince)\s+(?<u>dias|semanas|meses)\b", Opc);
    private static readonly Regex RxDiaDeCadaMes = new(
        @"\b(?:(?:el|los)\s+)?(?:dia\s+)?(?<d>\d{1,2})\s+de\s+cada\s+mes\b|\bcada\s+mes\s+(?:el\s+)?(?:dia\s+)?(?<d>\d{1,2})\b", Opc);
    private static readonly Regex RxVariosDias = new(
        @"\b(?:cada|todos\s+los|todas\s+las|los)\s+(?:" + Dias + @")s?(?:\s*(?:,|y|e)\s*(?:" + Dias + @")s?)+\b", Opc);
    private static readonly Regex RxDia = new(@"\b(?:" + Dias + @")\b", Opc);

    private static readonly Dictionary<string, int> Cantidades = new()
    {
        ["un"] = 1, ["una"] = 1, ["uno"] = 1, ["dos"] = 2, ["tres"] = 3, ["cuatro"] = 4, ["cinco"] = 5, ["seis"] = 6,
        ["siete"] = 7, ["ocho"] = 8, ["nueve"] = 9, ["diez"] = 10, ["quince"] = 15, ["veinte"] = 20, ["treinta"] = 30,
    };

    // Números escritos con letras que el parser sabe leer: montos ("ochenta y cinco soles") y horas ("a las ocho").
    private const string Palabra = "(?:uno|una|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez|once|doce|trece|catorce|quince|dieciseis|diecisiete|dieciocho|diecinueve|veinte|veintiuno|veintidos|veintitres|veinticuatro|veinticinco|veintiseis|veintisiete|veintiocho|veintinueve|treinta|cuarenta|cincuenta|sesenta|setenta|ochenta|noventa|cien|ciento|doscientos|trescientos|cuatrocientos|quinientos|seiscientos|setecientos|ochocientos|novecientos)";
    private static readonly Regex RxMontoEnLetras = new(@"\b" + Palabra + @"(?:\s+" + Palabra + @")*(?:\s+y\s+" + Palabra + @")?(?=\s+soles?\b)", Opc);
    private static readonly Regex RxHoraEnLetras = new(@"(?<=\ba\s+las?\s+)(?:una|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez|once|doce)\b", Opc);
    private static readonly Dictionary<string, int> Valores = new()
    {
        ["uno"] = 1, ["una"] = 1, ["dos"] = 2, ["tres"] = 3, ["cuatro"] = 4, ["cinco"] = 5, ["seis"] = 6, ["siete"] = 7, ["ocho"] = 8,
        ["nueve"] = 9, ["diez"] = 10, ["once"] = 11, ["doce"] = 12, ["trece"] = 13, ["catorce"] = 14, ["quince"] = 15,
        ["dieciseis"] = 16, ["diecisiete"] = 17, ["dieciocho"] = 18, ["diecinueve"] = 19, ["veinte"] = 20, ["veintiuno"] = 21,
        ["veintidos"] = 22, ["veintitres"] = 23, ["veinticuatro"] = 24, ["veinticinco"] = 25, ["veintiseis"] = 26,
        ["veintisiete"] = 27, ["veintiocho"] = 28, ["veintinueve"] = 29, ["treinta"] = 30, ["cuarenta"] = 40, ["cincuenta"] = 50,
        ["sesenta"] = 60, ["setenta"] = 70, ["ochenta"] = 80, ["noventa"] = 90, ["cien"] = 100, ["ciento"] = 100,
        ["doscientos"] = 200, ["trescientos"] = 300, ["cuatrocientos"] = 400, ["quinientos"] = 500, ["seiscientos"] = 600,
        ["setecientos"] = 700, ["ochocientos"] = 800, ["novecientos"] = 900,
    };

    private static string NumerosEnLetras(string s)
    {
        s = Reemplazar(s, RxMontoEnLetras, m => m.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(Valores.ContainsKey).Sum(w => Valores[w]).ToString(CultureInfo.InvariantCulture));
        return Reemplazar(s, RxHoraEnLetras, m => Valores[m.Value].ToString(CultureInfo.InvariantCulture));
    }

    // Busca en el texto sin tildes (mismo largo) y reemplaza en el original, de atrás hacia adelante.
    private static string Reemplazar(string s, Regex rx, Func<Match, string> nuevo)
    {
        foreach (var m in rx.Matches(Texto.Normalizar(s)).Reverse())
            s = s.Remove(m.Index, m.Length).Insert(m.Index, nuevo(m));
        return s;
    }

    private static int Cantidad(string n) => int.TryParse(n, out var v) ? v : Cantidades[n];

    private static readonly Regex RxClitico = new(@"^(?<v>\p{L}{3,})ale\b\s*(?:(?:un|una|unos|unas)\s+)?(?<resto>.*)$", Opc);
    private static readonly Regex RxFinDeSemana = new(@"\b(?:(?:todos\s+)?los\s+)?(?:fines|cada\s+fin)\s+de\s+semana\b", Opc);
    private static readonly Regex RxLunesAViernes = new(@"\b(?:de\s+)?lunes\s+a\s+viernes\b", Opc);
    private static readonly Regex RxSeparador = new(
        @"\s*(?:(?<!\d)[,;](?!\d)|\s+y\s+(?:luego|despues|ademas)\s+|\s+(?:luego|despues)\s+|\s+y\s+(?=(?:el\s+|este\s+)?(?:pr[oó]ximo\s+)?(?:lunes|martes|mi[eé]rcoles|jueves|viernes|s[aá]bado|domingo)\b|pasado\s+ma[ñn]ana\b|ma[ñn]ana\b|hoy\b|el\s+\d))\s*", Opc | RegexOptions.IgnoreCase);

    /// <summary>
    /// Interpreta una frase que puede traer varias cosas ("el 5 es el cumpleaños de Martín, cómprale un
    /// regalo el 3") y devuelve un recordatorio por cada una, conectados entre sí (HU-08, HU-09).
    /// </summary>
    public static IReadOnlyList<ResultadoParser> InterpretarVarios(string frase, DateTime ahora)
    {
        var dijo = (frase ?? "").Trim();
        var original = Autocorregir(dijo);

        // "Los fines de semana" o "lunes y miércoles": un recordatorio por cada día.
        var normalizado = Texto.Normalizar(original);
        var repetidos = RxFinDeSemana.Match(normalizado);
        var diasRep = repetidos.Success ? new[] { "sábado", "domingo" } : null;
        if (!repetidos.Success && (repetidos = RxLunesAViernes.Match(normalizado)).Success)
            diasRep = ["lunes", "martes", "miércoles", "jueves", "viernes"];
        if (!repetidos.Success && (repetidos = RxVariosDias.Match(normalizado)).Success)
            diasRep = RxDia.Matches(repetidos.Value).Select(d => d.Value).Distinct().ToArray();
        if (diasRep is not null)
        {
            var sinDias = (original.Remove(repetidos.Index, repetidos.Length) + " ").Trim();
            return diasRep.Select(d => Interpretar($"{sinDias} cada {d}", ahora) with { Dijiste = dijo }).ToList();
        }

        var partes = Dividir(original, ahora);
        if (partes.Count <= 1)
            return [Interpretar(original, ahora) with { Dijiste = dijo }];

        var resultados = new List<ResultadoParser>();
        foreach (var parte in partes)
        {
            var persona = resultados.Select(r => r.Persona).LastOrDefault(p => p is not null);
            var referencia = resultados.Select(r => r.FechaHora).LastOrDefault(f => f is not null);
            var contexto = new ContextoFrase(persona, referencia is null ? null : DateOnly.FromDateTime(referencia.Value));

            resultados.Add(Interpretar(parte, ahora, contexto) with { Dijiste = dijo });
        }

        return resultados;
    }

    // --- autocorrector: palabras que el parser necesita, mal dictadas o mal escritas ---

    // Palabras largas: se aceptan con una letra de más, de menos, cambiada o dos letras al revés
    // (dos errores si la palabra tiene 9 letras o más). Las cortas no, porque chocan con palabras
    // reales ("sábado" y "salado", "noche" y "coche"); para esas solo los errores típicos de abajo.
    private static readonly string[] Claves =
        ["miércoles", "viernes", "septiembre", "setiembre", "noviembre", "diciembre", "febrero", "octubre", "recuérdame", "cumpleaños", "mediodía"];

    private static readonly Dictionary<string, string> ErroresTipicos = new()
    {
        ["mñana"] = "mañana", ["mañna"] = "mañana", ["mañaa"] = "mañana", ["maañana"] = "mañana", ["mañanna"] = "mañana",
        ["sabdo"] = "sábado", ["sabao"] = "sábado", ["sbado"] = "sábado", ["sabaod"] = "sábado",
        ["juevs"] = "jueves", ["juves"] = "jueves", ["lunse"] = "lunes", ["lnues"] = "lunes",
        ["marets"] = "martes", ["matres"] = "martes", ["domngo"] = "domingo", ["dominog"] = "domingo",
    };

    // Parecidas a una clave pero son otra palabra.
    private static readonly HashSet<string> NoCorregir = ["recuerdale", "recuerdalo", "recuerdales", "recuerdan"];

    private static readonly Regex RxPalabra = new(@"\p{L}+", Opc);
    private static readonly Regex RxALasPegado = new(@"\b([Aa])la(s?)(?=\s+\d)", Opc);
    private static readonly Regex RxAmPmConPuntos = new(@"(?<=\d\s*)([AaPp])\.\s*[Mm]\.?(?![\p{L}\d])", Opc);

    /// <summary>Corrige "sabdo", "miercole", "alas 5" o "7 p. m." antes de interpretar.</summary>
    public static string Autocorregir(string frase)
    {
        frase = RxALasPegado.Replace(frase, "$1 la$2");
        frase = RxAmPmConPuntos.Replace(frase, m => char.ToLowerInvariant(m.Groups[1].Value[0]) + "m");
        return RxPalabra.Replace(frase, m =>
        {
            var w = Texto.Normalizar(m.Value);
            if (w.Length < 5 || NoCorregir.Contains(w)) return m.Value;

            string? nueva = ErroresTipicos.GetValueOrDefault(w);
            if (nueva is null)
            {
                var mejor = int.MaxValue;
                foreach (var clave in Claves)
                {
                    var c = Texto.Normalizar(clave);
                    if (c == w) return m.Value;
                    var d = Distancia(w, c);
                    if (d <= (c.Length >= 9 ? 2 : 1) && d < mejor) (mejor, nueva) = (d, clave);
                }
            }

            if (nueva is null) return m.Value;
            return char.IsUpper(m.Value[0]) ? char.ToUpperInvariant(nueva[0]) + nueva[1..] : nueva;
        });
    }

    // Letras de más, de menos, cambiadas o dos vecinas al revés ("vienres").
    private static int Distancia(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 2) return int.MaxValue;
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
            {
                var costo = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + costo);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[a.Length, b.Length];
    }

    // Parte la frase en trozos, pero un trozo sin acción ("mañana", "a las 5") se pega al vecino.
    private static List<string> Dividir(string original, DateTime ahora)
    {
        var partes = new List<string>();
        var pendiente = "";

        foreach (var trozo in RxSeparador.Split(original).Select(s => s.Trim()).Where(s => s.Length > 0))
        {
            var texto = $"{pendiente} {trozo}".Trim();
            if (Interpretar(texto, ahora).Titulo.Length > 0)
            {
                partes.Add(texto);
                pendiente = "";
            }
            else if (partes.Count > 0)
            {
                partes[^1] = $"{partes[^1]} {trozo}";
            }
            else
            {
                pendiente = texto;
            }
        }

        if (pendiente.Length > 0) partes.Add(pendiente);
        return partes;
    }

    public static ResultadoParser Interpretar(string frase, DateTime ahora, ContextoFrase? contexto = null)
    {
        var dijo = (frase ?? "").Trim();
        var original = NumerosEnLetras(Autocorregir(dijo));
        var t = new Texto(original);
        var hoy = DateOnly.FromDateTime(ahora);

        // --- monto ---
        decimal? monto = null;
        var m = t.Consumir(RxMontoSoles) ?? t.Consumir(RxMontoSimbolo);
        if (m is not null)
            monto = decimal.Parse(m.Groups["n"].Value.Replace(',', '.'), CultureInfo.InvariantCulture);

        // --- hora ---
        TimeOnly? hora = null;
        DateOnly? fecha = null;

        // "Cada mañana" o "todas las noches": diario, a la hora de esa parte del día.
        var cadaMomento = t.Consumir(RxCadaMomento);

        // "En 2 horas" o "en media hora": fecha y hora salen de ahora, redondeadas a 5 minutos.
        if ((m = t.Consumir(RxEnDuracion)) is not null)
        {
            var cuanto = m.Groups["n"].Value == "media" ? 0.5 : Cantidad(m.Groups["n"].Value);
            var enHoras = m.Groups["u"].Value.StartsWith('h');
            var llegada = ahora.AddMinutes(Math.Round(enHoras ? cuanto * 60 : cuanto));
            llegada = new DateTime(llegada.Year, llegada.Month, llegada.Day, llegada.Hour, llegada.Minute, 0).AddMinutes((5 - llegada.Minute % 5) % 5);
            fecha = DateOnly.FromDateTime(llegada);
            hora = TimeOnly.FromDateTime(llegada);
        }
        else if ((m = t.Consumir(RxHoraALas) ?? t.Consumir(RxHoraAmPm) ?? t.Consumir(RxHoraDeLa) ?? t.Consumir(RxHora24)) is not null)
        {
            var hTxt = m.Groups["h"].Value;
            var h = hTxt == "una" ? 1 : int.Parse(hTxt, CultureInfo.InvariantCulture);
            var min = m.Groups["m"].Success ? int.Parse(m.Groups["m"].Value, CultureInfo.InvariantCulture) : 0;
            var ap = m.Groups["ap"].Success ? m.Groups["ap"].Value.Replace(".", "") : null;
            var per = m.Groups["per"].Success ? m.Groups["per"].Value : null;
            hora = ResolverHora(h, min, ap, per);
        }
        else if (t.Consumir(RxMediodia) is not null)
        {
            hora = new TimeOnly(12, 0);
        }

        if (hora is null && cadaMomento is not null)
            hora = HoraDeMomento(cadaMomento.Groups["per"].Value);
        else if (hora is null && t.Consumir(RxTemprano) is not null)
            hora = new TimeOnly(7, 0);

        if (hora is null)
        {
            m = t.Consumir(RxEstaMomento);
            if (m is not null)
            {
                fecha = hoy;
                hora = HoraDeMomento(m.Groups["per"].Value);
            }
            else if ((m = t.Consumir(RxEnMomento)) is not null)
            {
                hora = HoraDeMomento(m.Groups["per"].Value);
            }
        }

        // --- repetición ---
        var repeticion = Repeticion.Ninguna;
        var intervalo = 1;
        DayOfWeek? diaSemanaRep = null;

        if ((m = t.Consumir(RxCadaN)) is not null)
        {
            intervalo = Math.Max(1, Cantidad(m.Groups["n"].Value));
            repeticion = m.Groups["u"].Value[0] switch { 'd' => Repeticion.Diaria, 's' => Repeticion.Semanal, _ => Repeticion.Mensual };
        }
        else if ((m = t.Consumir(RxDiaDeCadaMes)) is not null)
        {
            repeticion = Repeticion.Mensual;
            fecha ??= ProximoDiaDelMes(int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture), hoy);
        }
        else if ((m = t.Consumir(RxSemanalDia)) is not null)
        {
            repeticion = Repeticion.Semanal;
            diaSemanaRep = ADayOfWeek(m.Groups["dow"].Value);
        }
        else if (t.Consumir(RxDiaria) is not null) repeticion = Repeticion.Diaria;
        else if (t.Consumir(RxSemanal) is not null) repeticion = Repeticion.Semanal;
        else if (t.Consumir(RxMensual) is not null) repeticion = Repeticion.Mensual;
        else if (t.Consumir(RxAnual) is not null) repeticion = Repeticion.Anual;
        else if (cadaMomento is not null) repeticion = Repeticion.Diaria;

        // --- fecha ---
        if (fecha is null)
        {
            if (t.Consumir(RxPasadoManana) is not null) fecha = hoy.AddDays(2);
            else if (t.Consumir(RxManana) is not null) fecha = hoy.AddDays(1);
            else if (t.Consumir(RxHoy) is not null) fecha = hoy;
            else if (t.Consumir(RxFinDeMes) is not null) fecha = new DateOnly(hoy.Year, hoy.Month, DateTime.DaysInMonth(hoy.Year, hoy.Month));
            else if ((m = t.Consumir(RxEnDias)) is not null)
                fecha = hoy.AddDays(Cantidad(m.Groups["n"].Value) * (m.Groups["u"].Value[0] == 's' ? 7 : 1));
            else if (t.Consumir(RxProximaSemana) is not null) fecha = ProximoDiaSemana(DayOfWeek.Monday, hoy, null, default);
            else if (t.Consumir(RxProximoMes) is not null) fecha = new DateOnly(hoy.Year, hoy.Month, 1).AddMonths(1);
            else if (t.Consumir(RxElFinDeSemana) is not null) fecha = ProximoDiaSemana(DayOfWeek.Saturday, hoy, null, default);
            else if ((m = t.Consumir(RxDiaMes)) is not null)
                fecha = ResolverDiaMes(m, hoy);
            else if ((m = t.Consumir(RxDiaSemana)) is not null)
                fecha = ProximoDiaSemana(ADayOfWeek(m.Groups["dow"].Value), hoy, hora, TimeOnly.FromDateTime(ahora));
            else if ((m = t.Consumir(RxDiaNumero)) is not null)
            {
                var dia = int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture);

                // "El 3" después de "el 5 de noviembre" es el 3 del mismo mes.
                fecha = contexto?.Fecha is { } referencia && Valida(referencia.Year, referencia.Month, dia)
                    ? new DateOnly(referencia.Year, referencia.Month, dia)
                    : ProximoDiaDelMes(dia, hoy);
            }
        }

        // Lo que la repetición permite deducir cuando no se dijo el día.
        if (fecha is null)
        {
            if (repeticion == Repeticion.Diaria)
                fecha = hora is null || hora.Value > TimeOnly.FromDateTime(ahora) ? hoy : hoy.AddDays(1);
            else if (repeticion == Repeticion.Semanal && diaSemanaRep is not null)
                fecha = ProximoDiaSemana(diaSemanaRep.Value, hoy, hora, TimeOnly.FromDateTime(ahora));
        }

        // --- cumpleaños ---
        var esCumple = RxEsCumple.IsMatch(t.Normalizado);
        string? nombreCumple = null;
        string titulo;
        var cumple = RxCumple.Match(t.Normalizado);
        if (cumple.Success)
        {
            nombreCumple = NombreCumple(original, cumple);
            titulo = "Cumpleaños de " + nombreCumple;
        }
        else
        {
            titulo = LimpiarTitulo(t.Resto());
            titulo = esCumple ? "Cumpleaños" : AplicarClitico(titulo, contexto?.Persona);
        }

        if (esCumple && repeticion == Repeticion.Ninguna)
            repeticion = Repeticion.Anual;

        if (monto is not null && titulo.Length > 0 && !esCumple)
            titulo += $" (S/ {monto.Value.ToString("0.##", CultureInfo.InvariantCulture)})";

        var categoria = esCumple ? Categoria.Cumpleanos : DetectarCategoria(t.NormalizadoOriginal);

        // --- qué falta ---
        var faltan = new List<DatoFaltante>();
        var palabras = titulo.Length == 0 ? 0 : titulo.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        var sinNingunDato = fecha is null && hora is null && repeticion == Repeticion.Ninguna;
        if (titulo.Length == 0 || (palabras == 1 && sinNingunDato && !esCumple))
            faltan.Add(DatoFaltante.Accion);
        if (fecha is null)
            faltan.Add(DatoFaltante.Dia);

        DateTime? fechaHora = fecha is null ? null : fecha.Value.ToDateTime(hora ?? TimeOnly.MinValue);

        var opciones = faltan.Contains(DatoFaltante.Accion) && titulo.Length > 0 ? Aclaraciones.Para(titulo) : null;

        return new ResultadoParser(
            dijo,
            original,
            titulo,
            fechaHora,
            hora,
            hora is null,
            repeticion,
            monto,
            categoria,
            faltan,
            ConstruirPregunta(faltan, titulo, nombreCumple),
            nombreCumple,
            opciones,
            intervalo);
    }

    /// <summary>
    /// Completa un recordatorio al que le faltaba un dato: junta lo que ya se entendió con la
    /// respuesta y lo interpreta de nuevo, pero conserva lo que la persona dijo al principio.
    /// </summary>
    public static ResultadoParser Completar(ResultadoParser previo, string respuesta, DateTime ahora, ContextoFrase? contexto = null)
    {
        string texto;
        if (!previo.Faltan.Contains(DatoFaltante.Accion))
            texto = $"{previo.Fuente} {respuesta}";
        else if (previo.Titulo.Length > 0)
            texto = respuesta; // era una palabra suelta: la respuesta dice qué recordar
        else
            texto = $"{respuesta} {previo.Fuente}"; // solo se había dicho la fecha

        return Interpretar(texto, ahora, contexto) with { Dijiste = previo.Dijiste };
    }

    /// <summary>Arma el recordatorio con la opción que se eligió al toque ("Vacuna"). Todavía falta el día.</summary>
    public static ResultadoParser ConOpcion(ResultadoParser previo, OpcionAclaracion opcion, DateTime ahora)
    {
        if (opcion.EsOtro) return previo;
        return Interpretar(opcion.Titulo, ahora) with { Dijiste = previo.Dijiste };
    }

    /// <summary>Completa el día con una fecha elegida en el calendario (HU-14). Conserva la hora si se dijo.</summary>
    public static ResultadoParser ConFecha(ResultadoParser previo, DateOnly fecha)
    {
        var faltan = previo.Faltan.Where(f => f != DatoFaltante.Dia).ToList();
        return previo with
        {
            FechaHora = fecha.ToDateTime(previo.Hora ?? TimeOnly.MinValue),
            Faltan = faltan,
            Pregunta = faltan.Count == 0 ? null : previo.Pregunta,
        };
    }

    // "Cómprale un regalo" -> "Comprar regalo para Martín".
    private static string AplicarClitico(string titulo, string? persona)
    {
        if (titulo.Length == 0) return titulo;

        var m = RxClitico.Match(Texto.Normalizar(titulo));
        if (!m.Success) return titulo;

        var verbo = m.Groups["v"].Value + "ar";
        var resto = titulo[m.Groups["resto"].Index..].Trim();

        var armado = char.ToUpperInvariant(verbo[0]) + verbo[1..];
        if (resto.Length > 0) armado += " " + resto;
        if (persona is not null) armado += " para " + persona;
        return armado;
    }

    private static string? ConstruirPregunta(List<DatoFaltante> faltan, string titulo, string? nombreCumple)
    {
        if (faltan.Count == 0) return null;

        if (faltan[0] == DatoFaltante.Accion)
        {
            if (titulo.Length == 0) return "¿Qué quieres recordar?";
            var palabra = titulo.ToLowerInvariant();
            var articulo = palabra.EndsWith('a') ? "de la" : "del";
            return $"¿Qué quieres recordar {articulo} {palabra}?";
        }

        return nombreCumple is not null ? $"¿Qué día cumple {nombreCumple}?" : "¿Qué día?";
    }

    private static string NombreCumple(string original, Match cumple)
    {
        var pos = cumple.Groups["pos"];
        var n1 = cumple.Groups["n1"];
        var n2 = cumple.Groups["n2"];

        var sb = new StringBuilder();
        if (pos.Success) sb.Append(original.AsSpan(pos.Index, pos.Length).Trim()).Append(' ');
        sb.Append(original.AsSpan(n1.Index, n1.Length));

        // Un segundo nombre solo si va con mayúscula ("Martín Pérez"); si no, es otra palabra de la frase.
        if (n2.Success && char.IsUpper(original[n2.Index]))
            sb.Append(' ').Append(original.AsSpan(n2.Index, n2.Length));

        return sb.ToString();
    }

    private static TimeOnly? ResolverHora(int h, int min, string? ap, string? per)
    {
        if (h > 23 || min > 59) return null;

        if (ap == "pm")
        {
            if (h < 12) h += 12;
        }
        else if (ap == "am")
        {
            if (h == 12) h = 0;
        }
        else if (per is not null)
        {
            if (per.StartsWith("ma", StringComparison.Ordinal) && per != "madrugada")
            {
                if (h == 12) h = 0;
            }
            else if (per is "tarde" or "noche")
            {
                if (h < 12) h += 12;
                else if (h == 12 && per == "noche") h = 0;
            }
        }
        else if (h is >= 1 and <= 6)
        {
            // Sin aclaración, "a las 3" se entiende como de la tarde; "a las 9" queda de la mañana.
            h += 12;
        }

        return new TimeOnly(h, min);
    }

    private static TimeOnly HoraDeMomento(string momento) => momento switch
    {
        "tarde" => new TimeOnly(16, 0),
        "noche" => new TimeOnly(20, 0),
        _ => new TimeOnly(8, 0),
    };

    private static DateOnly? ResolverDiaMes(Match m, DateOnly hoy)
    {
        var dia = int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture);
        var mes = NumeroMes(m.Groups["mes"].Value);

        if (m.Groups["a"].Success)
        {
            var anio = int.Parse(m.Groups["a"].Value, CultureInfo.InvariantCulture);
            return Valida(anio, mes, dia) ? new DateOnly(anio, mes, dia) : null;
        }

        for (var anio = hoy.Year; anio <= hoy.Year + 4; anio++)
        {
            if (!Valida(anio, mes, dia)) continue;
            var f = new DateOnly(anio, mes, dia);
            if (f >= hoy) return f;
        }

        return null;
    }

    private static int NumeroMes(string nombre) => nombre switch
    {
        "enero" => 1,
        "febrero" => 2,
        "marzo" => 3,
        "abril" => 4,
        "mayo" => 5,
        "junio" => 6,
        "julio" => 7,
        "agosto" => 8,
        "septiembre" or "setiembre" => 9,
        "octubre" => 10,
        "noviembre" => 11,
        _ => 12,
    };

    private static bool Valida(int anio, int mes, int dia) =>
        mes is >= 1 and <= 12 && dia >= 1 && dia <= DateTime.DaysInMonth(anio, mes);

    private static DateOnly? ProximoDiaDelMes(int dia, DateOnly hoy)
    {
        if (dia is < 1 or > 31) return null;

        var y = hoy.Year;
        var mes = hoy.Month;
        for (var i = 0; i < 14; i++)
        {
            if (Valida(y, mes, dia))
            {
                var f = new DateOnly(y, mes, dia);
                if (f >= hoy) return f;
            }

            mes++;
            if (mes > 12) { mes = 1; y++; }
        }

        return null;
    }

    private static DateOnly ProximoDiaSemana(DayOfWeek dow, DateOnly hoy, TimeOnly? hora, TimeOnly horaActual)
    {
        var diff = ((int)dow - (int)hoy.DayOfWeek + 7) % 7;
        if (diff == 0 && !(hora is not null && hora.Value > horaActual))
            diff = 7;
        return hoy.AddDays(diff);
    }

    private static DayOfWeek ADayOfWeek(string nombre) => nombre switch
    {
        "lunes" => DayOfWeek.Monday,
        "martes" => DayOfWeek.Tuesday,
        "miercoles" => DayOfWeek.Wednesday,
        "jueves" => DayOfWeek.Thursday,
        "viernes" => DayOfWeek.Friday,
        "sabado" => DayOfWeek.Saturday,
        _ => DayOfWeek.Sunday,
    };

    // Murmullos que el dictado devuelve: "mmm", "hmm", "eh", "ehm".
    private static readonly Regex RxRuido = new(@"^(?:[^aeiouy\d]+|[aeou]+[hm]+)$", Opc);
    private static readonly Regex RxPregunta = new(@"^(?:que\s+(?:hora|dia|fecha)\b|cual\s+es\b|cuanto\b|como\s+esta\b|hola\b|hello\b|hi\b|what\b|how\b|where\b|who\b|when\b|why\b)", Opc);
    private static readonly Regex RxIngles = new(@"\b(?:the|and|remind|tomorrow|today|at|to|my|call|buy|pay|meeting|tonight)\b", Opc);

    /// <summary>Por qué la frase no se guarda (una pregunta o inglés), o null si se puede interpretar.</summary>
    public static string? MotivoDeRechazo(string frase)
    {
        var n = Texto.Normalizar(frase).TrimStart(' ', '¿', '¡');
        if (Regex.Matches(n, @"[\p{L}\d]+").All(w => RxRuido.IsMatch(w.Value)))
            return "No te escuché bien. Toca y habla de nuevo.";
        if (RxPregunta.IsMatch(n)) return "Yo solo anoto y recuerdo. Dime qué quieres soltar.";
        if (RxIngles.Matches(n).Count >= 2) return "Por ahora te entiendo en español.";
        return null;
    }

    /// <summary>Palabras que la persona enseñó cambiando el tema de un recordatorio ("zapatillas" va en Compras).</summary>
    public static Dictionary<string, Categoria> Aprendidas { get; } = new();

    private static readonly HashSet<string> PalabrasNoAprender = ["para", "como", "cumpleanos", "cumplea"];

    private static IEnumerable<string> PalabrasLargas(string normalizado) =>
        Regex.Split(normalizado, @"[^a-z0-9ñ]+").Where(w => w.Length > 3 && !PalabrasNoAprender.Contains(w));

    /// <summary>La próxima vez que aparezcan estas palabras, el recordatorio irá a ese tema.</summary>
    public static void Aprender(string titulo, Categoria categoria)
    {
        foreach (var w in PalabrasLargas(Texto.Normalizar(titulo)))
            Aprendidas[w] = categoria;
    }

    private static Categoria DetectarCategoria(string normalizado)
    {
        foreach (var w in PalabrasLargas(normalizado))
            if (Aprendidas.TryGetValue(w, out var aprendida))
                return aprendida;

        foreach (var (cat, rx) in ReglasCategoria)
            if (rx.IsMatch(normalizado))
                return cat;
        return Categoria.Otro;
    }

    private static string LimpiarTitulo(string s)
    {
        s = Regex.Replace(s, @"\s+", " ").Trim();
        s = Regex.Replace(s, @"\s+([,.;:])", "$1");
        s = s.Trim(' ', ',', '.', ';', ':', '¡', '!', '¿', '?');

        var cambio = true;
        while (cambio && s.Length > 0)
        {
            cambio = false;

            var inicio = RxInicioRelleno.Match(Texto.Normalizar(s));
            if (inicio.Success && inicio.Length < s.Length)
            {
                s = s[inicio.Length..].TrimStart();
                cambio = true;
            }

            var fin = RxFinRelleno.Match(Texto.Normalizar(s));
            if (fin.Success && fin.Index > 0)
            {
                s = s[..fin.Index].TrimEnd(' ', ',', ';', '.');
                cambio = true;
            }
        }

        return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    }

    /// <summary>
    /// Texto original con una copia sin tildes ni mayúsculas del mismo largo, para buscar
    /// con expresiones regulares y marcar lo que ya se entendió.
    /// </summary>
    private sealed class Texto
    {
        private readonly string _original;
        private readonly string _normalizadoOriginal;
        private readonly char[] _trabajo;
        private readonly bool[] _usado;

        public Texto(string original)
        {
            _original = original;
            _normalizadoOriginal = Normalizar(original);
            _trabajo = _normalizadoOriginal.ToCharArray();
            _usado = new bool[original.Length];
        }

        public string Normalizado => new(_trabajo);

        public string NormalizadoOriginal => _normalizadoOriginal;

        public Match? Consumir(Regex rx)
        {
            var m = rx.Match(Normalizado);
            if (!m.Success) return null;

            for (var i = m.Index; i < m.Index + m.Length; i++)
            {
                _trabajo[i] = ' ';
                _usado[i] = true;
            }

            return m;
        }

        public string Resto()
        {
            var sb = new StringBuilder(_original.Length);
            for (var i = 0; i < _original.Length; i++)
                sb.Append(_usado[i] ? ' ' : _original[i]);
            return sb.ToString();
        }

        public static string Normalizar(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (var c in s)
            {
                sb.Append(char.ToLowerInvariant(c) switch
                {
                    'á' => 'a',
                    'é' => 'e',
                    'í' => 'i',
                    'ó' => 'o',
                    'ú' or 'ü' => 'u',
                    var x => x,
                });
            }

            return sb.ToString();
        }
    }
}
