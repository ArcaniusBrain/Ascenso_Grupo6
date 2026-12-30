using MongoDB.Driver;
using Testcontainers.MongoDb;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;

/// <summary>
/// Contenedor MongoDB efímero (Testcontainers) compartido por las pruebas de las proyecciones de lectura de S6.
/// Usa Docker por defecto. El modo local exige una instancia de prueba efímera de loopback. Cada prueba debe usar su propia base con <see cref="CrearBaseAislada"/>.
/// </summary>
public sealed class MongoLecturaFixture : IAsyncLifetime
{
    private MongoDbContainer? _contenedor;

    public string ConnectionString { get; private set; } = null!;

    public IMongoClient Cliente { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var puerto = Environment.GetEnvironmentVariable("ASCENSO_TEST_MONGO_PORT");
        if (puerto != null)
        {
            if (!int.TryParse(puerto, out var port) || port is < 1024 or > 65535)
                throw new InvalidOperationException("Puerto local inválido");
            ConnectionString = $"mongodb://127.0.0.1:{port}/?directConnection=true";
            var admin = new MongoClient(ConnectionString).GetDatabase("admin");
            var opciones = await admin.RunCommandAsync<MongoDB.Bson.BsonDocument>(
                new MongoDB.Bson.BsonDocument("getCmdLineOpts", 1));
            var ruta = Path.GetFullPath(opciones["parsed"]["storage"]["dbPath"].AsString);
            if (!ruta.StartsWith(Path.Combine(Path.GetTempPath(), "ascenso_rf40_"), StringComparison.OrdinalIgnoreCase)
                || !Guid.TryParseExact(Path.GetFileName(ruta)["ascenso_rf40_".Length..], "N", out _))
                throw new InvalidOperationException("Se requiere MongoDB temporal aislado de RF-40.");
        }
        else
        {
            _contenedor = new MongoDbBuilder("mongo:7").Build();
            await _contenedor.StartAsync();
            ConnectionString = _contenedor.GetConnectionString();
        }
        Cliente = new MongoClient(ConnectionString);
    }

    public IMongoDatabase CrearBaseAislada(string prefijo = "prueba") =>
        Cliente.GetDatabase($"{prefijo}_{Guid.NewGuid():N}");

    public async Task DisposeAsync()
    {
        if (_contenedor != null) await _contenedor.DisposeAsync();
    }
}

[CollectionDefinition(Nombre)]
public sealed class ColeccionMongoLectura : ICollectionFixture<MongoLecturaFixture>
{
    public const string Nombre = "MongoLectura";
}
