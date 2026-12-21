using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.DatosPago;
using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Pruebas HTTP E2E de RF-20 sobre la API de S4: pagos en dos pasos con OTP, incidencias, resolución y DatosPago cifrados.
/// </summary>
public sealed class PagosYDatosPagoApiTests : IAsyncLifetime
{
    private static readonly Guid LuisId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MariaId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid FinanzasId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid ProgramaArte = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid UniversidadUcab = Guid.Parse("88888888-8888-8888-8888-888888888888");
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly ValidadorOtpApiFalso _otp = new();
    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private sealed class ValidadorOtpApiFalso : IValidadorOtp
    {
        public string Modo { get; set; } = "OK";

        public Task ValidarYConsumirAsync(
            Guid usuarioId,
            TipoOperacionSensible operacion,
            Guid recursoId,
            Guid challengeId,
            string codigo,
            Guid operationId,
            CancellationToken ct = default) =>
            Modo switch
            {
                "INVALIDO" => throw ErroresOtp.Invalido(),
                "BLOQUEADO" => throw ErroresOtp.Bloqueado(),
                "NO_DISPONIBLE" => throw ErroresOtp.NoDisponible(),
                _ => Task.CompletedTask
            };
    }

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Hangfire:Habilitado", "false");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<BecaDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<BecaDbContext>>();
                services.AddDbContext<BecaDbContext>((sp, options) =>
                {
                    options.UseSqlite(_conexion);
                    options.AddInterceptors(sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>());
                });
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(new RelojFijoIntegracion(new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.FromHours(-4))));
                services.RemoveAll<IValidadorOtp>();
                services.AddSingleton<IValidadorOtp>(_otp);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();

            db.ReferenciasPersonas.AddRange(
                new ReferenciaPersona(LuisId, "V-20111222", "Luis Pérez"),
                new ReferenciaPersona(MariaId, "V-20333444", "María Gómez"));
            db.ReferenciasUniversidades.Add(new ReferenciaUniversidad(UniversidadUcab, "UCAB"));
            db.ReferenciasProgramas.Add(new ReferenciaPrograma(
                ProgramaArte,
                "Becas Arte",
                Alcance.Completo,
                ModalidadPago.Mensual,
                montoPorPeriodo: 1200m,
                presupuestoAprobado: 50000m,
                desembolsadoBase: 49500m));
            await db.SaveChangesAsync();
        }

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    private async Task<(Guid BecaId, Guid DesembolsoId)> SembrarBecaAsync(
        Guid postulanteId,
        decimal montoDesembolso = 300m,
        ModalidadPago modalidad = ModalidadPago.Mensual,
        DestinatarioDesembolso destinatario = DestinatarioDesembolso.Becario)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        var desembolsoId = Guid.NewGuid();
        var beca = new Beca(
            Guid.NewGuid(),
            postulanteId,
            ProgramaArte,
            Guid.NewGuid(),
            EstadoBeca.Activa,
            Alcance.Completo,
            modalidad,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab,
            desembolsos:
            [
                new Desembolso(
                    desembolsoId,
                    new CodigoPeriodo("2026-2"),
                    new DateOnly(2026, 10, 1),
                    new Dinero(montoDesembolso, "USD"),
                    destinatario,
                    EstadoDesembolso.Programado)
            ]);

        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return (beca.Id, desembolsoId);
    }

    private static HttpRequestMessage CrearRequest(
        HttpMethod method,
        string url,
        Guid? usuarioId = null,
        string? rol = null,
        string? cedula = null,
        string? nombre = null,
        object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        if (usuarioId is { } uid)
        {
            req.Headers.Add("X-Actor-Usuario-Id", uid.ToString("D"));
        }

        if (!string.IsNullOrWhiteSpace(rol))
        {
            req.Headers.Add("X-Actor-Rol", rol);
        }

        if (!string.IsNullOrWhiteSpace(cedula))
        {
            req.Headers.Add("X-Actor-Cedula", cedula);
        }

        if (!string.IsNullOrWhiteSpace(nombre))
        {
            req.Headers.Add("X-Actor-Nombre", nombre);
        }

        if (body is not null)
        {
            req.Content = JsonContent.Create(body);
        }

        return req;
    }

    [Fact]
    public async Task FlujoPagosIncidenciaYResolucionHttp_Retorna201_200_422_409_429_503()
    {
        var (becaId, desembolsoId) = await SembrarBecaAsync(LuisId, 300m);

        // Sin actor -> 401
        var sinActor = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/becas/{becaId}/desembolsos/{desembolsoId}/pagos",
            body: new { fecha = "2026-10-01", monto = 300m, moneda = "USD", metodo = "transferencia", destinatario = "becario" }));
        Assert.Equal(HttpStatusCode.Unauthorized, sinActor.StatusCode);

        // Sin método -> 422
        var sinMetodo = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/becas/{becaId}/desembolsos/{desembolsoId}/pagos",
            FinanzasId,
            "FINANZAS",
            nombre: "Laura Finanzas",
            body: new { fecha = "2026-10-01", monto = 300m, moneda = "USD", metodo = "", destinatario = "becario" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sinMetodo.StatusCode);
        Assert.Equal("Indica el método del desembolso.", (await sinMetodo.Content.ReadFromJsonAsync<ProblemDetails>(JsonOpts))!.Detail);

        // Paso 1: registrar pago -> 201 Created
        var registrar = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/becas/{becaId}/desembolsos/{desembolsoId}/pagos",
            FinanzasId,
            "FINANZAS",
            nombre: "Laura Finanzas",
            body: new { fecha = "2026-10-01", monto = 300m, moneda = "USD", metodo = "transferencia bancaria", destinatario = "becario" }));
        Assert.Equal(HttpStatusCode.Created, registrar.StatusCode);
        var regDto = await registrar.Content.ReadFromJsonAsync<PagoRegistradoRespuesta>(JsonOpts);
        Assert.Equal("Registrado", regDto!.Estado);

        // OTP inválido -> 422, bloqueado -> 429, no disponible -> 503
        _otp.Modo = "INVALIDO";
        var otpMal = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/becas/{becaId}/pagos",
            FinanzasId,
            "FINANZAS",
            body: new { desembolsoId, pagoId = regDto.PagoId, operationId = Guid.NewGuid(), otp = new { challengeId = Guid.NewGuid(), codigo = "000000" } }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, otpMal.StatusCode);
        Assert.Equal("El código no es válido. No se confirmó el desembolso.", (await otpMal.Content.ReadFromJsonAsync<ProblemDetails>(JsonOpts))!.Detail);

        _otp.Modo = "BLOQUEADO";
        var otpBloq = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/becas/{becaId}/pagos",
            FinanzasId,
            "FINANZAS",
            body: new { desembolsoId, pagoId = regDto.PagoId, operationId = Guid.NewGuid(), otp = new { challengeId = Guid.NewGuid(), codigo = "000000" } }));
        Assert.Equal(HttpStatusCode.TooManyRequests, otpBloq.StatusCode);

        _otp.Modo = "NO_DISPONIBLE";
        var otp503 = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/becas/{becaId}/pagos",
            FinanzasId,
            "FINANZAS",
            body: new { desembolsoId, pagoId = regDto.PagoId, operationId = Guid.NewGuid(), otp = new { challengeId = Guid.NewGuid(), codigo = "000000" } }));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, otp503.StatusCode);

        // Paso 2: confirmar pago válido -> 200 OK
        _otp.Modo = "OK";
        var confirmar = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/becas/{becaId}/pagos",
            FinanzasId,
            "FINANZAS",
            nombre: "Laura Finanzas",
            body: new { desembolsoId, pagoId = regDto.PagoId, operationId = Guid.NewGuid(), otp = new { challengeId = Guid.NewGuid(), codigo = "123456" } }));
        Assert.Equal(HttpStatusCode.OK, confirmar.StatusCode);
        var confDto = await confirmar.Content.ReadFromJsonAsync<PagoConfirmadoRespuesta>(JsonOpts);
        Assert.Equal("CONFIRMADO", confDto!.Estado);

        // Marcar incidencia -> 200 OK; segunda marca -> 409 Conflict
        var marcar = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/desembolsos/{desembolsoId}/marcar-incidencia",
            FinanzasId,
            "FINANZAS",
            nombre: "Laura Finanzas",
            body: new { tipo = "FALLIDO", operationId = Guid.NewGuid() }));
        Assert.Equal(HttpStatusCode.OK, marcar.StatusCode);

        var dobleMarca = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/desembolsos/{desembolsoId}/marcar-incidencia",
            FinanzasId,
            "FINANZAS",
            body: new { tipo = "DEVUELTO", operationId = Guid.NewGuid() }));
        Assert.Equal(HttpStatusCode.Conflict, dobleMarca.StatusCode);

        // Resolver con monto que excede presupuesto (disponible 500, intentamos 800) -> 409 Conflict
        var excesoPresupuesto = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/desembolsos/{desembolsoId}/resolver",
            FinanzasId,
            "FINANZAS",
            body: new
            {
                descripcionResolucion = "Reintento bancario",
                fechaNuevoPago = "2026-10-03",
                montoNuevoPago = 800m,
                moneda = "USD",
                metodoNuevoPago = "transferencia bancaria",
                destinatario = "becario",
                operationId = Guid.NewGuid(),
                otp = new { challengeId = Guid.NewGuid(), codigo = "654321" }
            }));
        Assert.Equal(HttpStatusCode.Conflict, excesoPresupuesto.StatusCode);
        Assert.Equal("El desembolso excede el presupuesto aprobado del programa.", (await excesoPresupuesto.Content.ReadFromJsonAsync<ProblemDetails>(JsonOpts))!.Detail);

        // Resolver válido con 300 -> 200 OK y visible en GET calendario-desembolsos
        var resolverOk = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/desembolsos/{desembolsoId}/resolver",
            FinanzasId,
            "FINANZAS",
            nombre: "Carlos Finanzas",
            body: new
            {
                descripcionResolucion = "Se corrigió la cuenta y se transfirió de nuevo",
                fechaNuevoPago = "2026-10-03",
                montoNuevoPago = 300m,
                moneda = "USD",
                metodoNuevoPago = "transferencia bancaria",
                destinatario = "becario",
                operationId = Guid.NewGuid(),
                otp = new { challengeId = Guid.NewGuid(), codigo = "654321" }
            }));
        Assert.Equal(HttpStatusCode.OK, resolverOk.StatusCode);

        var getCal = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{becaId}/calendario-desembolsos",
            LuisId,
            "BECARIO",
            cedula: "V-20111222"));
        Assert.Equal(HttpStatusCode.OK, getCal.StatusCode);
        var calDto = await getCal.Content.ReadFromJsonAsync<CalendarioDesembolsosDto>(JsonOpts);
        var pagos = Assert.Single(calDto!.Desembolsos).Pagos!;
        Assert.Equal(2, pagos.Count);
        Assert.Equal("Fallido", pagos[0].Estado);
        Assert.Equal("Confirmado", pagos[1].Estado);
        Assert.Equal("Se corrigió la cuenta y se transfirió de nuevo", pagos[1].DescripcionResolucion);
    }

    /// <summary>
    /// Marca con el nombre del administrador (HU-20.2 Escenario 1; mostrar-desembolsos-pagos D7): el BFF envía
    /// <c>X-Actor-Nombre</c> codificado por porcentaje y el detalle muestra «Ana Pérez», no un identificador.
    /// </summary>
    [Fact]
    public async Task MarcaConElNombreDelAdministrador_DecodificaXActorNombreConTildes()
    {
        var (becaId, desembolsoId) = await SembrarBecaAsync(LuisId, 300m);
        const string nombreCodificado = "Ana%20P%C3%A9rez";

        var registrar = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/becas/{becaId}/desembolsos/{desembolsoId}/pagos",
            FinanzasId,
            "FINANZAS",
            nombre: nombreCodificado,
            body: new { fecha = "2026-10-01", monto = 300m, moneda = "USD", metodo = "transferencia bancaria", destinatario = "becario" }));
        Assert.Equal(HttpStatusCode.Created, registrar.StatusCode);
        var pago = await registrar.Content.ReadFromJsonAsync<PagoRegistradoRespuesta>(JsonOpts);

        var confirmar = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/becas/{becaId}/pagos",
            FinanzasId,
            "FINANZAS",
            nombre: nombreCodificado,
            body: new { desembolsoId, pagoId = pago!.PagoId, operationId = Guid.NewGuid(), otp = new { challengeId = Guid.NewGuid(), codigo = "123456" } }));
        Assert.Equal(HttpStatusCode.OK, confirmar.StatusCode);

        var marcar = await _client.SendAsync(CrearRequest(
            HttpMethod.Post,
            $"/api/v1/desembolsos/{desembolsoId}/marcar-incidencia",
            FinanzasId,
            "FINANZAS",
            nombre: nombreCodificado,
            body: new { tipo = "FALLIDO", operationId = Guid.NewGuid() }));
        Assert.Equal(HttpStatusCode.OK, marcar.StatusCode);
        var marca = await marcar.Content.ReadFromJsonAsync<IncidenciaRegistradaRespuesta>(JsonOpts);
        Assert.Equal("Ana Pérez", marca!.AutorNombre);

        var calendario = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{becaId}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS"));
        var dto = await calendario.Content.ReadFromJsonAsync<CalendarioDesembolsosDto>(JsonOpts);
        var pagoMarcado = Assert.Single(Assert.Single(dto!.Desembolsos).Pagos!);
        Assert.Equal("Ana Pérez", pagoMarcado.RegistradoPorNombre);
        Assert.Equal("Ana Pérez", pagoMarcado.ConfirmadoPorNombre);
        Assert.Equal("Ana Pérez", pagoMarcado.IncidenciaRegistradaPorNombre);
    }

    [Fact]
    public async Task DatosPagoHttp_TitularRegistraModificaYFinanzasConsultaEnmascaradoConBitacora()
    {
        var (becaLuisId, _) = await SembrarBecaAsync(LuisId);

        // Sin datos registrados -> 404
        var getVacio = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{becaLuisId}/datos-pago",
            LuisId,
            "BECARIO",
            cedula: "V-20111222"));
        Assert.Equal(HttpStatusCode.NotFound, getVacio.StatusCode);

        // Primer registro por Luis -> 200 OK, enmascarado ****1234
        const string cuenta1 = "01050011223344551234";
        var put1 = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaLuisId}/datos-pago",
            LuisId,
            "BECARIO",
            cedula: "V-20111222",
            nombre: "Luis Pérez",
            body: new
            {
                titular = "Luis Pérez",
                cedulaTitular = "V-20111222",
                banco = "Banco Mercantil",
                tipoCuenta = "Corriente",
                numeroCuenta = cuenta1,
                operationId = Guid.NewGuid(),
                otp = new { challengeId = Guid.NewGuid(), codigo = "111222" }
            }));
        Assert.Equal(HttpStatusCode.OK, put1.StatusCode);
        var rawPut1 = await put1.Content.ReadAsStringAsync();
        Assert.DoesNotContain(cuenta1, rawPut1);
        var dto1 = JsonSerializer.Deserialize<DatosPagoDto>(rawPut1, JsonOpts)!;
        Assert.Equal("****1234", dto1.NumeroCuentaEnmascarado);
        Assert.True(dto1.PuedeModificar);

        // Finanzas intenta modificar -> 403 Forbidden
        var putFinanzas = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaLuisId}/datos-pago",
            FinanzasId,
            "FINANZAS",
            nombre: "Laura Finanzas",
            body: new
            {
                titular = "Luis Pérez",
                cedulaTitular = "V-20111222",
                banco = "Otro",
                tipoCuenta = "Corriente",
                numeroCuenta = "0105999900009999",
                operationId = Guid.NewGuid(),
                otp = new { challengeId = Guid.NewGuid(), codigo = "111222" }
            }));
        Assert.Equal(HttpStatusCode.Forbidden, putFinanzas.StatusCode);

        // Otro becario (María) intenta consultar o modificar -> 403 Forbidden
        var getMariaSobreLuis = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{becaLuisId}/datos-pago",
            MariaId,
            "BECARIO",
            cedula: "V-20333444"));
        Assert.Equal(HttpStatusCode.Forbidden, getMariaSobreLuis.StatusCode);

        // Finanzas consulta -> 200 OK enmascarado + bitácora con nombre de Laura Finanzas
        var getFinanzas = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{becaLuisId}/datos-pago",
            FinanzasId,
            "FINANZAS",
            nombre: "Laura Finanzas"));
        Assert.Equal(HttpStatusCode.OK, getFinanzas.StatusCode);
        var rawGetFinanzas = await getFinanzas.Content.ReadAsStringAsync();
        Assert.DoesNotContain(cuenta1, rawGetFinanzas);
        var dtoFinanzas = JsonSerializer.Deserialize<DatosPagoDto>(rawGetFinanzas, JsonOpts)!;
        Assert.Equal("****1234", dtoFinanzas.NumeroCuentaEnmascarado);
        Assert.False(dtoFinanzas.PuedeModificar);
        Assert.Equal("Laura Finanzas", Assert.Single(dtoFinanzas.Consultas).UsuarioNombre);
    }
}
