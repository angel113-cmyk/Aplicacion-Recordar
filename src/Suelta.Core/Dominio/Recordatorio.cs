namespace Suelta.Core.Dominio;

/// <summary>
/// Un recordatorio guardado en el teléfono. Las fechas son la hora de pared de Lima
/// (sin zona); la conversión a UTC se hace solo al sincronizar con el servidor.
/// </summary>
public class Recordatorio
{
    /// <summary>Días de anticipación del aviso de un cumpleaños (HU-07, HU-22).</summary>
    public const int DiasAvisoCumpleanos = 3;

    public Guid Id { get; set; }
    public string Titulo { get; set; } = "";
    public Categoria Categoria { get; set; } = Categoria.Otro;
    public DateTime? FechaHora { get; set; }
    public bool SinHora { get; set; }
    public Repeticion Repeticion { get; set; } = Repeticion.Ninguna;

    /// <summary>
    /// El día del mes original ("día 30"). Sirve para que un recordatorio mensual o anual
    /// no se corra de día después de pasar por un mes corto.
    /// </summary>
    public int? AnclaDia { get; set; }

    /// <summary>Cada cuántos días, semanas o meses se repite ("cada 2 semanas" = 2).</summary>
    /// <remarks>shortcut: solo vive en el teléfono (no se sincroniza), subir al servidor junto con una migración si se quiere respaldar.</remarks>
    public int Intervalo { get; set; } = 1;

    /// <summary>
    /// Cuándo vuelve a avisar tras tocar "En 1 hora" o "Mañana" (HU-21). Posponer no cambia
    /// la fecha original del recordatorio, solo el aviso.
    /// </summary>
    public DateTime? PospuestoHasta { get; set; }

    /// <summary>
    /// Cuántas veces se pospuso seguidas. Con 3 o más la app pide un día y una hora fijos.
    /// shortcut: solo vive en el teléfono (no se sincroniza), subir al servidor si se quiere compartir entre equipos.
    /// </summary>
    public int VecesPospuesto { get; set; }

    public decimal? Monto { get; set; }
    public string Dijiste { get; set; } = "";
    public bool Hecho { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }
    public DateTime? EliminadoEn { get; set; }

    public int DiasAvisoAnticipado => Categoria == Categoria.Cumpleanos ? DiasAvisoCumpleanos : 0;
}
