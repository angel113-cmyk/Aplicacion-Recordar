using Suelta.Core.Dominio;
using Suelta.Core.Formato;
using Suelta.Core.Parser;

namespace Suelta.Tests;

/// <summary>Partes del día, fechas habladas, comandos, varias cosas en una frase y ruido.</summary>
public class FrasesHabladasTests
{
    // Jueves 29 de octubre de 2026, 10:00.
    private static readonly DateTime Ahora = new(2026, 10, 29, 10, 0, 0);

    private static ResultadoParser P(string frase) => ParserLocal.Interpretar(frase, Ahora);

    [Theory]
    [InlineData("esta noche cenar con Ana", 20)]
    [InlineData("esta tarde sacar al perro", 16)]
    [InlineData("esta mañana tomar la pastilla", 8)]
    public void Partes_del_dia_de_hoy(string frase, int hora) =>
        Assert.Equal(new DateTime(2026, 10, 29, hora, 0, 0), P(frase).FechaHora);

    [Fact]
    public void Cada_manana_es_diario_a_las_8()
    {
        var r = P("tomar la pastilla cada mañana");
        Assert.Equal(Repeticion.Diaria, r.Repeticion);
        Assert.Equal(new DateTime(2026, 10, 30, 8, 0, 0), r.FechaHora);
        Assert.Equal("Tomar la pastilla", r.Titulo);
    }

    [Fact]
    public void Todas_las_noches_es_diario_a_las_20()
    {
        var r = P("sacar la basura todas las noches");
        Assert.Equal(Repeticion.Diaria, r.Repeticion);
        Assert.Equal(new DateTime(2026, 10, 29, 20, 0, 0), r.FechaHora);
        Assert.Equal("Sacar la basura", r.Titulo);
    }

    [Theory]
    [InlineData("ir al gimnasio la próxima semana", 2026, 11, 2)]
    [InlineData("pagar el seguro el próximo mes", 2026, 11, 1)]
    [InlineData("llamar al banco en 3 días", 2026, 11, 1)]
    [InlineData("llamar al banco dentro de 3 días", 2026, 11, 1)]
    [InlineData("llamar al banco en una semana", 2026, 11, 5)]
    [InlineData("llamar al banco en 2 semanas", 2026, 11, 12)]
    public void Fechas_habladas(string frase, int a, int m, int d)
    {
        var r = P(frase);
        Assert.Equal(new DateTime(a, m, d), r.FechaHora);
        Assert.True(r.Completo);
        Assert.Equal(Repeticion.Ninguna, r.Repeticion);
    }

    [Fact]
    public void El_fin_de_semana_es_el_proximo_sabado_sin_repetir()
    {
        var r = Assert.Single(ParserLocal.InterpretarVarios("lavar el auto el fin de semana", Ahora));
        Assert.Equal(new DateTime(2026, 10, 31), r.FechaHora);
        Assert.Equal(Repeticion.Ninguna, r.Repeticion);
        Assert.Equal("Lavar el auto", r.Titulo);
    }

    [Fact]
    public void Los_fines_de_semana_siguen_repitiendose()
    {
        Assert.Equal(2, ParserLocal.InterpretarVarios("salir los fines de semana", Ahora).Count);
    }

    [Fact]
    public void De_lunes_a_viernes_son_cinco_dias_semanales()
    {
        var r = ParserLocal.InterpretarVarios("ir al trabajo de lunes a viernes a las 8", Ahora);
        Assert.Equal(5, r.Count);
        Assert.All(r, x => Assert.Equal(Repeticion.Semanal, x.Repeticion));
        Assert.All(r, x => Assert.Equal("Ir al trabajo", x.Titulo));
        Assert.All(r, x => Assert.Equal(8, x.FechaHora!.Value.Hour));

        var guardados = r.Select(x => new Recordatorio { Titulo = x.Titulo, Repeticion = x.Repeticion, FechaHora = x.FechaHora }).ToList();
        Assert.Equal("De lunes a viernes", FormatoFechas.DiasDeLaSemana(guardados));
        Assert.Null(FormatoFechas.DiasDeLaSemana(guardados.Take(2).ToList()));
    }

    [Fact]
    public void Temprano_son_las_7()
    {
        Assert.Equal(new DateTime(2026, 10, 30, 7, 0, 0), P("mañana temprano ir al banco").FechaHora);
    }

    [Theory]
    [InlineData("anota comprar pan mañana", "Comprar pan")]
    [InlineData("apunta llamar a Ana mañana", "Llamar a Ana")]
    [InlineData("anótame comprar pan mañana", "Comprar pan")]
    [InlineData("pon un recordatorio para llamar a mamá mañana", "Llamar a mamá")]
    [InlineData("tengo cita con el dentista mañana", "Cita con el dentista")]
    [InlineData("pagar 120 soles de la mensualidad mañana", "Pagar la mensualidad (S/ 120)")]
    public void Comandos_y_montos_no_quedan_en_el_titulo(string frase, string titulo) =>
        Assert.Equal(titulo, P(frase).Titulo);

    [Theory]
    [InlineData("pagar la luz y el agua el viernes", "Pagar la luz y el agua")]
    [InlineData("comprar pan y la leche mañana", "Comprar pan y la leche")]
    public void Una_sola_cosa_con_y_no_se_parte(string frase, string titulo) =>
        Assert.Equal(titulo, Assert.Single(ParserLocal.InterpretarVarios(frase, Ahora)).Titulo);

    [Fact]
    public void Y_seguido_de_un_dia_separa_dos_cosas()
    {
        var r = ParserLocal.InterpretarVarios("Llamar a mamá y el sábado ir al médico", Ahora);
        Assert.Equal(2, r.Count);
        Assert.Equal("Llamar a mamá", r[0].Titulo);
        Assert.Equal("Ir al médico", r[1].Titulo);
        Assert.Equal(new DateTime(2026, 10, 31), r[1].FechaHora);
    }

    [Theory]
    [InlineData("mañana a las 5 de la tarde")]
    [InlineData("mañana 5 de la tarde")]
    public void Solo_cuando_pregunta_que_recordar(string frase)
    {
        var r = Assert.Single(ParserLocal.InterpretarVarios(frase, Ahora));
        Assert.Equal("", r.Titulo);
        Assert.Equal("¿Qué quieres recordar?", r.Pregunta);
        Assert.Equal(new DateTime(2026, 10, 30, 17, 0, 0), r.FechaHora);

        var completo = ParserLocal.Completar(r, "ir al médico", Ahora);
        Assert.True(completo.Completo);
        Assert.Equal("Ir al médico", completo.Titulo);
        Assert.Equal(new DateTime(2026, 10, 30, 17, 0, 0), completo.FechaHora);
    }

    [Theory]
    [InlineData("mmm")]
    [InlineData("hmm mmm")]
    [InlineData("eh...")]
    public void Ruido_no_se_guarda(string frase) =>
        Assert.Equal("No te escuché bien. Toca y habla de nuevo.", ParserLocal.MotivoDeRechazo(frase));

    [Theory]
    [InlineData("y pan")]
    [InlineData("ir al banco")]
    public void Frases_cortas_reales_pasan(string frase) => Assert.Null(ParserLocal.MotivoDeRechazo(frase));
}

/// <summary>Autocorrector: palabras clave mal dictadas o mal escritas.</summary>
public class AutocorrectorTests
{
    // Jueves 29 de octubre de 2026, 10:00.
    private static readonly DateTime Ahora = new(2026, 10, 29, 10, 0, 0);

    private static ResultadoParser P(string frase) => ParserLocal.Interpretar(frase, Ahora);

    [Theory]
    [InlineData("pagar la luz el miercole", 2026, 11, 4)]
    [InlineData("pagar la luz el vienres", 2026, 10, 30)]
    [InlineData("pagar la luz el sabdo", 2026, 10, 31)]
    [InlineData("pagar la luz mñana", 2026, 10, 30)]
    [InlineData("pagar la luz el 3 de noviembe", 2026, 11, 3)]
    [InlineData("pagar la luz el 3 de setiembr", 2027, 9, 3)]
    public void Dias_y_meses_mal_escritos(string frase, int a, int m, int d)
    {
        var r = P(frase);
        Assert.Equal(new DateTime(a, m, d), r.FechaHora?.Date);
        Assert.Equal("Pagar la luz", r.Titulo);
    }

    [Theory]
    [InlineData("mañana alas 5 llamar a Ana", 17, 0)]
    [InlineData("mañana a las 7 p. m. llamar a Ana", 19, 0)]
    [InlineData("mañana a las 7 a. m. llamar a Ana", 7, 0)]
    public void Errores_del_dictado_en_la_hora(string frase, int h, int min)
    {
        var r = P(frase);
        Assert.Equal(new DateTime(2026, 10, 30, h, min, 0), r.FechaHora);
        Assert.Equal("Llamar a Ana", r.Titulo);
    }

    [Fact]
    public void Recuerdame_mal_escrito_no_queda_en_el_titulo() =>
        Assert.Equal("Comprar pan", P("recuedame comprar pan mañana").Titulo);

    [Fact]
    public void Cumpleanos_mal_escrito() =>
        Assert.Equal("Cumpleaños de Martín", P("cumpleaos de Martín el 5 de noviembre").Titulo);

    [Theory]
    [InlineData("comprar sal y salado mañana", "Comprar sal y salado")]
    [InlineData("llevar el coche mañana", "Llevar el coche")]
    [InlineData("comprar manzana mañana", "Comprar manzana")]
    [InlineData("jugar domino mañana", "Jugar domino")]
    public void Palabras_reales_parecidas_no_se_tocan(string frase, string titulo) =>
        Assert.Equal(titulo, P(frase).Titulo);

    [Fact]
    public void Dijiste_conserva_lo_que_se_dijo()
    {
        Assert.Equal("pagar la luz el sabdo", P("pagar la luz el sabdo").Dijiste);
    }
}
