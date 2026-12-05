using Ascenso.Messaging.Outbox;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S5.SeguimientoAcademico.IntegrationTests;

/// <summary>Base SQLite en archivo temporal con el esquema de S5 y los triggers de inmutabilidad.</summary>
internal sealed class BaseDatosPrueba : IAsyncDisposable
{
    private readonly SqliteConnection _conexion;

    public string Archivo { get; }

    private BaseDatosPrueba(string archivo, SqliteConnection conexion)
    {
        Archivo = archivo;
        _conexion = conexion;
    }

    public static async Task<BaseDatosPrueba> CrearAsync()
    {
        var archivo = Path.Combine(Path.GetTempPath(), $"ascenso-s5-{Guid.NewGuid():N}.db");
        var conexion = new SqliteConnection($"Data Source={archivo}");
        await conexion.OpenAsync();

        var baseDatos = new BaseDatosPrueba(archivo, conexion);
        await using var db = baseDatos.CrearContexto();
        await db.Database.EnsureCreatedAsync();
        await db.Database.ExecuteSqlRawAsync(RegistroDecisionSqlAppendOnly.SqlTriggersSqlite);
        await db.Database.ExecuteSqlRawAsync(SqlInmutabilidadReportes.SqlTriggersSqlite);
        return baseDatos;
    }

    public void ConfigurarOpciones(DbContextOptionsBuilder opciones) =>
        opciones.UseSqlite($"Data Source={Archivo}");

    public SeguimientoDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<SeguimientoDbContext>()
            .UseSqlite($"Data Source={Archivo}")
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    public async ValueTask DisposeAsync()
    {
        await _conexion.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (File.Exists(Archivo))
        {
            File.Delete(Archivo);
        }
    }
}

internal sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
{
    public DateTimeOffset Ahora { get; set; } = ahora;
    public DateTimeOffset AhoraUtc => Ahora.ToUniversalTime();
    public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(Ahora);
    public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
}

/// <summary>Datos de prueba: Becas Ingeniería, Universidad del Norte/Sur, Pedro (Sur) y Lucía (Norte).</summary>
internal static class Datos
{
    public static readonly Guid BecasIngenieria = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    public static readonly Guid BecasArte = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    public static readonly Guid UniversidadNorte = Guid.Parse("dddddddd-0000-0000-0000-000000000001");
    public static readonly Guid UniversidadSur = Guid.Parse("dddddddd-0000-0000-0000-000000000002");
    public static readonly Guid UsuarioPedro = Guid.Parse("cccccccc-0000-0000-0000-000000000001");
    public static readonly Guid UsuarioLucia = Guid.Parse("cccccccc-0000-0000-0000-000000000002");
    public static readonly Guid EnlaceNorteA = Guid.Parse("cccccccc-0000-0000-0000-0000000000a1");
    public static readonly Guid EnlaceNorteB = Guid.Parse("cccccccc-0000-0000-0000-0000000000a2");
    public static readonly Guid EnlaceSur = Guid.Parse("cccccccc-0000-0000-0000-0000000000b1");
    public static readonly Guid Coordinador = Guid.Parse("cccccccc-0000-0000-0000-0000000000c1");
    public static readonly Guid BecaPedro = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    public static readonly Guid BecaLucia = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    public static DateTimeOffset Caracas(int anio, int mes, int dia, int hora, int minuto = 0) =>
        new(anio, mes, dia, hora, minuto, 0, TimeSpan.FromHours(-4));

    public static async Task SembrarAsync(SeguimientoDbContext db)
    {
        db.ReferenciasPeriodos.AddRange(
            new ReferenciaPeriodoRegistrado { CodigoPeriodo = "2026-1" },
            new ReferenciaPeriodoRegistrado { CodigoPeriodo = "2026-2" });
        db.ReferenciasUniversidades.AddRange(
            new ReferenciaUniversidadAliada { UniversidadId = UniversidadNorte, Nombre = "Universidad del Norte", ViaDatosAcademicos = "MANUAL" },
            new ReferenciaUniversidadAliada { UniversidadId = UniversidadSur, Nombre = "Universidad del Sur", ViaDatosAcademicos = "API" });
        db.ReferenciasPersonas.AddRange(
            new ReferenciaPersonaBecaria { PostulanteId = UsuarioPedro, NombreCompleto = "Pedro Gómez" },
            new ReferenciaPersonaBecaria { PostulanteId = UsuarioLucia, NombreCompleto = "Lucía Pérez" });
        db.ReferenciasBecas.AddRange(
            new ReferenciaBecaSeguimiento
            {
                BecaId = BecaPedro, ProgramaId = BecasIngenieria, UniversidadId = UniversidadSur,
                PostulanteId = UsuarioPedro, PropietarioUsuarioId = UsuarioPedro, CodigoPeriodo = "2026-2"
            },
            new ReferenciaBecaSeguimiento
            {
                BecaId = BecaLucia, ProgramaId = BecasIngenieria, UniversidadId = UniversidadNorte,
                PostulanteId = UsuarioLucia, PropietarioUsuarioId = UsuarioLucia, CodigoPeriodo = "2026-2"
            });
        await db.SaveChangesAsync();
    }
}
