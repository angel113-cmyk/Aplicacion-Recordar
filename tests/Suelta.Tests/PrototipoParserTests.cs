using Suelta.Core.Dominio;
using Suelta.Core.Formato;
using Suelta.Core.Parser;
using Suelta.Core.Servicios;

namespace Suelta.Tests;

/// <summary>Lo que el prototipo entendía y la app todavía no: números en letras, duraciones, intervalos.</summary>
public class PrototipoParserTests
{
    // Jueves 29 de octubre de 2026, 10:00.
    private static readonly DateTime Ahora = new(2026, 10, 29, 10, 0, 0);

    [Fact]
    public void Monto_en_letras()
    {
        var r = ParserLocal.Interpretar("pagar la luz ochenta y cinco soles el viernes", Ahora);
        Assert.Equal(85m, r.Monto);
        Assert.Equal(new DateTime(2026, 10, 30), r.FechaHora?.Date);
        Assert.Equal("pagar la luz ochenta y cinco soles el viernes", r.Dijiste);
    }

    [Fact]
    public void Hora_en_letras()
    {
        var r = ParserLocal.Interpretar("mañana a las ocho pastilla", Ahora);
        Assert.Equal(new DateTime(2026, 10, 30, 8, 0, 0), r.FechaHora);
    }

    [Theory]
    [InlineData("llamar a mamá en 2 horas", 12, 0)]
    [InlineData("llamar a mamá en media hora", 10, 30)]
    [InlineData("llamar a mamá en 20 minutos", 10, 20)]
    public void En_una_duracion(string frase, int h, int min)
    {
        var r = ParserLocal.Interpretar(frase, Ahora);
        Assert.Equal(new DateTime(2026, 10, 29, h, min, 0), r.FechaHora);
        Assert.Equal("Llamar a mamá", r.Titulo);
        Assert.True(r.Completo);
    }

    [Fact]
    public void Cada_tres_dias_empieza_hoy()
    {
        var r = ParserLocal.Interpretar("regar las plantas cada 3 días a las 6 pm", Ahora);
        Assert.Equal(Repeticion.Diaria, r.Repeticion);
        Assert.Equal(3, r.Intervalo);
        Assert.Equal(new DateTime(2026, 10, 29, 18, 0, 0), r.FechaHora);
    }

    [Fact]
    public void Cada_dos_semanas_pregunta_el_dia()
    {
        var r = ParserLocal.Interpretar("cambiar el filtro cada dos semanas", Ahora);
        Assert.Equal(Repeticion.Semanal, r.Repeticion);
        Assert.Equal(2, r.Intervalo);
        Assert.Contains(DatoFaltante.Dia, r.Faltan);
    }

    [Fact]
    public void El_15_de_cada_mes()
    {
        var r = ParserLocal.Interpretar("pagar el alquiler el 15 de cada mes", Ahora);
        Assert.Equal(Repeticion.Mensual, r.Repeticion);
        Assert.Equal(new DateTime(2026, 11, 15), r.FechaHora?.Date);
        Assert.Equal("Pagar el alquiler", r.Titulo);
    }

    [Fact]
    public void Fin_de_mes_y_en_tres_dias()
    {
        Assert.Equal(new DateTime(2026, 10, 31), ParserLocal.Interpretar("pagar internet a fin de mes", Ahora).FechaHora?.Date);
        Assert.Equal(new DateTime(2026, 11, 1), ParserLocal.Interpretar("sacar cita en 3 días", Ahora).FechaHora?.Date);
    }

    [Fact]
    public void Varios_dias_son_un_recordatorio_por_dia()
    {
        var r = ParserLocal.InterpretarVarios("pastilla los lunes y miércoles a las 8 am", Ahora);
        Assert.Equal(2, r.Count);
        Assert.All(r, x => Assert.Equal(Repeticion.Semanal, x.Repeticion));
        Assert.Equal(DayOfWeek.Monday, r[0].FechaHora!.Value.DayOfWeek);
        Assert.Equal(DayOfWeek.Wednesday, r[1].FechaHora!.Value.DayOfWeek);
    }

    [Fact]
    public void El_motor_respeta_el_intervalo()
    {
        var r = new Recordatorio { Repeticion = Repeticion.Semanal, Intervalo = 2, FechaHora = new DateTime(2026, 10, 29, 9, 0, 0) };
        Assert.Equal(new DateTime(2026, 11, 12, 9, 0, 0), Repeticiones.Siguiente(r, Ahora));
        Assert.Equal("Cada 2 semanas", FormatoFechas.EtiquetaRepeticion(r));
    }

    [Fact]
    public void Lo_aprendido_manda_sobre_las_reglas()
    {
        ParserLocal.Aprendidas.Clear();
        try
        {
            ParserLocal.Aprender("Zapatillas de Lucciano", Categoria.Auto);
            Assert.Equal(Categoria.Auto, ParserLocal.Interpretar("zapatillas mañana", Ahora).Categoria);
        }
        finally { ParserLocal.Aprendidas.Clear(); }
    }
}

public class FiltroDeEntradaTests
{
    [Theory]
    [InlineData("¿Qué hora es?")]
    [InlineData("hola")]
    [InlineData("remind me to call my mom")]
    public void Rechaza_preguntas_e_ingles(string frase) => Assert.NotNull(ParserLocal.MotivoDeRechazo(frase));

    [Theory]
    [InlineData("Mañana a las 8 pastilla")]
    [InlineData("Comprar zapatillas de Lucciano")]
    public void Deja_pasar_recordatorios(string frase) => Assert.Null(ParserLocal.MotivoDeRechazo(frase));
}
