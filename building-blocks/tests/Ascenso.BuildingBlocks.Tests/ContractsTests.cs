using System.Reflection;
using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.BuildingBlocks.Tests;

public sealed class ContractsTests
{
    private static readonly string[] PropiedadesProhibidas =
    [
        "Password", "Clave", "Contrasena", "NumeroCuenta", "CuentaBancaria",
        "IngresoFamiliar", "ComposicionFamiliar", "Token", "Secret", "OtpCodigo"
    ];

    [Fact]
    public void IntegrationEventEnvelope_SerializaYDeserializaCorrectamente()
    {
        var payload = new OfertaEmitidaV1(
            OfertaId: Guid.NewGuid(),
            ReservaId: Guid.NewGuid(),
            PostulacionId: Guid.NewGuid(),
            PostulanteId: Guid.NewGuid(),
            ProgramaId: Guid.NewGuid(),
            CicloId: Guid.NewGuid(),
            CodigoPeriodo: "2026-2",
            MontoTotalReservado: 16000m,
            DuracionPeriodos: 8,
            Moneda: "USD",
            FechaLimite: new DateOnly(2026, 12, 15));

        var sobre = new IntegrationEventEnvelope<OfertaEmitidaV1>(
            EventId: Guid.NewGuid(),
            EventType: "OfertaEmitida",
            SchemaVersion: 1,
            AggregateId: payload.OfertaId,
            OccurredAtUtc: DateTimeOffset.UtcNow,
            Producer: "S4",
            CorrelationId: Guid.NewGuid(),
            CausationId: Guid.NewGuid(),
            Payload: payload);

        var json = JsonSerializer.Serialize(sobre);
        var recuperado = JsonSerializer.Deserialize<IntegrationEventEnvelope<OfertaEmitidaV1>>(json);

        Assert.NotNull(recuperado);
        Assert.Equal(sobre.EventId, recuperado!.EventId);
        Assert.Equal(sobre.Payload, recuperado.Payload);
    }

    [Fact]
    public void BecaSuspendidaV1_MensajeAnteriorSinMotivo_SigueDeserializando()
    {
        // Mensaje v1 publicado antes de agregar Motivo y AccionRequerida (cambio compatible, suspender-beca).
        const string jsonAnterior =
            """{"BecaId":"11111111-1111-1111-1111-111111111111","PostulanteId":"22222222-2222-2222-2222-222222222222","ProgramaId":"33333333-3333-3333-3333-333333333333","TipoSuspension":"SUSPENSION","FechaRevision":"2026-11-15"}""";

        var evento = JsonSerializer.Deserialize<BecaSuspendidaV1>(jsonAnterior);

        Assert.NotNull(evento);
        Assert.Equal(new DateOnly(2026, 11, 15), evento!.FechaRevision);
        Assert.Null(evento.Motivo);
        Assert.Null(evento.AccionRequerida);
    }

    [Fact]
    public void BecaSuspendidaV1_ConMotivo_ViajaEnElSobre()
    {
        var payload = new BecaSuspendidaV1(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "SUSPENSION", null,
            Motivo: "Constancia de matrícula pendiente",
            AccionRequerida: "Entregar la constancia de matrícula");

        var json = JsonSerializer.Serialize(payload);
        var recuperado = JsonSerializer.Deserialize<BecaSuspendidaV1>(json);

        Assert.Equal(payload, recuperado);
        Assert.Null(recuperado!.FechaRevision);
    }

    [Fact]
    public void BecaActivadaV1_MensajeAnteriorSinUniversidad_SigueDeserializando()
    {
        // Mensaje v1 publicado antes de agregar UniversidadId (cambio compatible, registrar-reporte-academico).
        const string jsonAnterior =
            """{"BecaId":"11111111-1111-1111-1111-111111111111","PostulanteId":"22222222-2222-2222-2222-222222222222","ProgramaId":"33333333-3333-3333-3333-333333333333","CodigoPeriodo":"2026-2"}""";

        var evento = JsonSerializer.Deserialize<BecaActivadaV1>(jsonAnterior);

        Assert.NotNull(evento);
        Assert.Equal("2026-2", evento!.CodigoPeriodo);
        Assert.Null(evento.UniversidadId);
    }

    [Fact]
    public void BecaActivadaV1_ConUniversidad_ViajaEnElSobre()
    {
        var payload = new BecaActivadaV1(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-2", UniversidadId: Guid.NewGuid());

        var recuperado = JsonSerializer.Deserialize<BecaActivadaV1>(JsonSerializer.Serialize(payload));

        Assert.Equal(payload, recuperado);
        Assert.NotNull(recuperado!.UniversidadId);
    }

    [Fact]
    public void RevisionSuspensionAlcanzadaV1_SerializaYDeserializa()
    {
        var payload = new RevisionSuspensionAlcanzadaV1(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "Constancia de matrícula pendiente", new DateOnly(2026, 11, 15));

        var recuperado = JsonSerializer.Deserialize<RevisionSuspensionAlcanzadaV1>(JsonSerializer.Serialize(payload));

        Assert.Equal(payload, recuperado);
    }

    [Fact]
    public void RevisionSuspensionAlcanzadaV1_MensajeAnteriorSinTipo_SigueDeserializando()
    {
        // Mensaje v1 publicado antes de agregar TipoSuspension (cambio compatible, pausar-y-reactivar-beca).
        const string jsonAnterior =
            """{"BecaId":"11111111-1111-1111-1111-111111111111","PostulanteId":"22222222-2222-2222-2222-222222222222","ProgramaId":"33333333-3333-3333-3333-333333333333","SuspensionId":"44444444-4444-4444-4444-444444444444","Motivo":"Constancia de matrícula pendiente","FechaRevision":"2026-11-15"}""";

        var evento = JsonSerializer.Deserialize<RevisionSuspensionAlcanzadaV1>(jsonAnterior);

        Assert.NotNull(evento);
        Assert.Equal(new DateOnly(2026, 11, 15), evento!.FechaRevision);
        Assert.Null(evento.TipoSuspension);
    }

    [Fact]
    public void RevisionSuspensionAlcanzadaV1_DePausa_ViajaConSuTipo()
    {
        var payload = new RevisionSuspensionAlcanzadaV1(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "Pausa", new DateOnly(2027, 3, 1), TipoSuspension: "PAUSA");

        var recuperado = JsonSerializer.Deserialize<RevisionSuspensionAlcanzadaV1>(JsonSerializer.Serialize(payload));

        Assert.Equal(payload, recuperado);
        Assert.Equal("PAUSA", recuperado!.TipoSuspension);
    }

    [Fact]
    public void CompromisoRequeridoV1_SerializaYDeserializa()
    {
        var payload = new CompromisoRequeridoV1(
            Guid.NewGuid(),
            ExigeCompromiso: true,
            CondicionesCompromiso: "Cumplir 40 horas de servicio por periodo",
            ActualizadoEnUtc: DateTimeOffset.UtcNow);

        var recuperado = JsonSerializer.Deserialize<CompromisoRequeridoV1>(JsonSerializer.Serialize(payload));

        Assert.Equal(payload, recuperado);
        Assert.True(recuperado!.ExigeCompromiso);
        Assert.Equal("Cumplir 40 horas de servicio por periodo", recuperado.CondicionesCompromiso);
    }

    [Theory]
    [InlineData(true, 40)]
    [InlineData(false, null)]
    public void CondicionesPermanenciaConfiguradasV1_SerializaYDeserializa_ConYSinHorasServicio(bool exigeHoras, int? horas)
    {
        var evento = new CondicionesPermanenciaConfiguradasV1(
            ProgramaId: Guid.NewGuid(),
            PromedioMinimo: 14.5m,
            ExigeHorasServicio: exigeHoras,
            HorasServicio: horas,
            ReportesExigidos: ["Entrega del reporte académico", "Constancia de inscripción"],
            DuracionMaxPausaMeses: 6,
            DescripcionRenovacion: "Renovación semestral con promedio mínimo.",
            ActualizadoEnUtc: new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));

        var json = JsonSerializer.Serialize(evento);
        var recuperado = JsonSerializer.Deserialize<CondicionesPermanenciaConfiguradasV1>(json);

        Assert.NotNull(recuperado);
        Assert.Equal(evento.ProgramaId, recuperado!.ProgramaId);
        Assert.Equal(14.5m, recuperado.PromedioMinimo);
        Assert.Equal(exigeHoras, recuperado.ExigeHorasServicio);
        Assert.Equal(horas, recuperado.HorasServicio);
        Assert.Equal(evento.ReportesExigidos, recuperado.ReportesExigidos);
        Assert.Equal(6, recuperado.DuracionMaxPausaMeses);
        Assert.Equal(evento.ActualizadoEnUtc, recuperado.ActualizadoEnUtc);
    }

    [Theory]
    [InlineData("SUSPENSION")]
    [InlineData("LLAMADO_ATENCION,SUSPENSION,REVOCACION")]
    public void PoliticaConsecuenciasConfiguradaV1_SerializaYDeserializa(string codigos)
    {
        var contempladas = codigos.Split(',');
        var evento = new PoliticaConsecuenciasConfiguradaV1(
            ProgramaId: Guid.NewGuid(),
            Contempladas: contempladas,
            Descripcion: "Política del programa ante incumplimientos.",
            ActualizadoEnUtc: new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));

        var json = JsonSerializer.Serialize(evento);
        var recuperado = JsonSerializer.Deserialize<PoliticaConsecuenciasConfiguradaV1>(json);

        Assert.NotNull(recuperado);
        Assert.Equal(evento.ProgramaId, recuperado!.ProgramaId);
        Assert.Equal(contempladas, recuperado.Contempladas);
        Assert.Equal(evento.Descripcion, recuperado.Descripcion);
        Assert.Equal(evento.ActualizadoEnUtc, recuperado.ActualizadoEnUtc);
    }

    [Theory]
    [InlineData("LLAMADO_ATENCION")]
    [InlineData("SUSPENSION")]
    [InlineData("REVOCACION")]
    public void ConsecuenciaPermanenciaAplicadaV1_SerializaYDeserializa_SinJustificacionInterna(string consecuencia)
    {
        var evento = new ConsecuenciaPermanenciaAplicadaV1(
            EvaluacionCumplimientoId: Guid.NewGuid(),
            BecaId: Guid.NewGuid(),
            CodigoPeriodo: "2026-2",
            CondicionesIncumplidas: ["Promedio mínimo 14"],
            Consecuencia: consecuencia,
            SiguientePaso: "Presentar plan de recuperación académica",
            AplicadaUtc: new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));

        var json = JsonSerializer.Serialize(evento);
        var recuperado = JsonSerializer.Deserialize<ConsecuenciaPermanenciaAplicadaV1>(json);

        Assert.NotNull(recuperado);
        Assert.Equal(evento.EvaluacionCumplimientoId, recuperado!.EvaluacionCumplimientoId);
        Assert.Equal(evento.BecaId, recuperado.BecaId);
        Assert.Equal("2026-2", recuperado.CodigoPeriodo);
        Assert.Equal(evento.CondicionesIncumplidas, recuperado.CondicionesIncumplidas);
        Assert.Equal(consecuencia, recuperado.Consecuencia);
        Assert.Equal(evento.SiguientePaso, recuperado.SiguientePaso);
        Assert.Equal(evento.AplicadaUtc, recuperado.AplicadaUtc);
        Assert.DoesNotContain(
            typeof(ConsecuenciaPermanenciaAplicadaV1).GetProperties(),
            p => p.Name.Contains("Justificacion", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RenovacionSolicitadaV1_SerializaYDeserializa_ConYSinReserva(bool excede)
    {
        var payload = new RenovacionSolicitadaV1(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2027-1",
            excede ? Guid.NewGuid() : null, excede, 2000m, "USD");

        var recuperado = JsonSerializer.Deserialize<RenovacionSolicitadaV1>(JsonSerializer.Serialize(payload));

        Assert.Equal(payload, recuperado);
        Assert.Equal(excede, recuperado!.ReservaId is not null);
    }

    [Fact]
    public void RenovacionAprobadaYRechazadaV1_SerializanYNoLlevanLaJustificacion()
    {
        var aprobada = new RenovacionAprobadaV1(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2027-1", Guid.NewGuid(), true, 1200m, "USD");
        var rechazada = new RenovacionRechazadaV1(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2027-1", null, false, 1200m, "USD");

        Assert.Equal(aprobada, JsonSerializer.Deserialize<RenovacionAprobadaV1>(JsonSerializer.Serialize(aprobada)));
        Assert.Equal(rechazada, JsonSerializer.Deserialize<RenovacionRechazadaV1>(JsonSerializer.Serialize(rechazada)));
        Assert.DoesNotContain(typeof(RenovacionAprobadaV1).GetProperties(), p => p.Name.Contains("Justificacion", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(typeof(RenovacionRechazadaV1).GetProperties(), p => p.Name.Contains("Justificacion", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("CUMPLE")]
    [InlineData("NO_CUMPLE")]
    public void CumplimientoEvaluadoV1_SerializaYDeserializa(string resultado)
    {
        var payload = new CumplimientoEvaluadoV1(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-2", resultado, DateTimeOffset.UtcNow);

        var recuperado = JsonSerializer.Deserialize<CumplimientoEvaluadoV1>(JsonSerializer.Serialize(payload));

        Assert.Equal(payload, recuperado);
    }

    [Fact]
    public void ContratosDeIntegracion_NoExponenEntidadesDeDominioNiDatosProhibidos()
    {
        var assembly = typeof(IntegrationEventEnvelope<>).Assembly;
        var tiposPublicos = assembly.GetExportedTypes();

        Assert.NotEmpty(tiposPublicos);

        foreach (var tipo in tiposPublicos)
        {
            Assert.False(EsSubtipoDeEntidad(tipo), $"El contrato {tipo.Name} no debe heredar de Entidad<TId>.");

            foreach (var propiedad in tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var prohibida = PropiedadesProhibidas.FirstOrDefault(p =>
                    propiedad.Name.Contains(p, StringComparison.OrdinalIgnoreCase));

                Assert.True(prohibida is null,
                    $"El contrato {tipo.Name}.{propiedad.Name} expone un campo sensible prohibido ({prohibida}).");
            }
        }
    }

    private static bool EsSubtipoDeEntidad(Type tipo)
    {
        var actual = tipo.BaseType;
        while (actual is not null)
        {
            if (actual.IsGenericType && actual.GetGenericTypeDefinition() == typeof(Entidad<>))
            {
                return true;
            }
            actual = actual.BaseType;
        }
        return false;
    }
}
