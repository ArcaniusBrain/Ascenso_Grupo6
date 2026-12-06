using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Construye becas de prueba en un estado dado (RF-21).</summary>
internal static class FabricaBecasPrueba
{
    public static readonly Guid ProgramaIngenieria = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    public static readonly Guid UniversidadNorte = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    /// <summary>01/10/2026 09:00 en UTC-4.</summary>
    public static readonly DateTimeOffset Ahora = new(2026, 10, 1, 9, 0, 0, TimeSpan.FromHours(-4));

    public static Beca Crear(
        EstadoBeca estado = EstadoBeca.Activa,
        Guid? programaId = null,
        IEnumerable<Suspension>? suspensiones = null) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            programaId ?? ProgramaIngenieria,
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
            suspensiones,
            UniversidadNorte);

    /// <summary>Beca suspendida por "Constancia de matrícula pendiente" con revisión el 15/11/2026.</summary>
    public static Beca SuspendidaConRevision(DateOnly? fechaRevision = null)
    {
        var beca = Crear();
        beca.Suspender(
            "Constancia de matrícula pendiente",
            "Entregar la constancia de matrícula",
            fechaRevision ?? new DateOnly(2026, 11, 15),
            indefinida: false,
            Ahora);
        beca.LimpiarEventos();
        return beca;
    }

    /// <summary>Beca suspendida por una pausa aprobada (RF-27), con el motivo "Pausa".</summary>
    public static Beca EnPausa() =>
        Crear(
            EstadoBeca.Suspendida,
            suspensiones:
            [
                new Suspension(
                    Guid.NewGuid(),
                    TipoSuspension.Pausa,
                    new Justificacion("Pausa"),
                    null,
                    new DateOnly(2027, 3, 1),
                    Ahora)
            ]);

    /// <summary>Instante en UTC-4 convertido a <see cref="DateTimeOffset"/>.</summary>
    public static DateTimeOffset EnCaracas(int anio, int mes, int dia, int hora, int minuto = 0) =>
        new(anio, mes, dia, hora, minuto, 0, TimeSpan.FromHours(-4));
}
