using MongoDB.Driver;
using Testcontainers.MongoDb;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;

/// <summary>
/// Contenedor MongoDB efímero (Testcontainers) compartido por las pruebas de las proyecciones de lectura de S6.
/// Requiere Docker. Cada prueba debe usar su propia base con <see cref="CrearBaseAislada"/>.
/// </summary>
public sealed class MongoLecturaFixture : IAsyncLifetime
{
    private readonly MongoDbContainer _contenedor = new MongoDbBuilder("mongo:7").Build();

    public string ConnectionString => _contenedor.GetConnectionString();

    public IMongoClient Cliente { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();
        Cliente = new MongoClient(ConnectionString);
    }

    public IMongoDatabase CrearBaseAislada(string prefijo = "prueba") =>
        Cliente.GetDatabase($"{prefijo}_{Guid.NewGuid():N}");

    public async Task DisposeAsync() => await _contenedor.DisposeAsync();
}

[CollectionDefinition(Nombre)]
public sealed class ColeccionMongoLectura : ICollectionFixture<MongoLecturaFixture>
{
    public const string Nombre = "MongoLectura";
}
