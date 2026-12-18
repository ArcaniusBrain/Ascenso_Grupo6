using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;

[Collection(ColeccionMongoLectura.Nombre)]
public sealed class LecturaMongoConexionTests
{
    private readonly MongoLecturaFixture _mongo;

    public LecturaMongoConexionTests(MongoLecturaFixture mongo) => _mongo = mongo;

    [Fact]
    public async Task AddLecturaMongo_ConConexionConfigurada_RegistraBaseDeLecturaOperativa()
    {
        var nombreBase = $"conexion_{Guid.NewGuid():N}";
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LecturaMongo:ConnectionString"] = _mongo.ConnectionString,
                ["LecturaMongo:Database"] = nombreBase
            })
            .Build();

        await using var proveedor = new ServiceCollection().AddLecturaMongo(configuracion).BuildServiceProvider();

        var baseDatos = proveedor.GetRequiredService<IMongoDatabase>();
        var respuesta = await baseDatos.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));

        Assert.Equal(nombreBase, baseDatos.DatabaseNamespace.DatabaseName);
        Assert.Equal(1.0, respuesta["ok"].ToDouble());
    }

    [Fact]
    public void AddLecturaMongo_SinConexion_NoRegistraCliente()
    {
        var configuracion = new ConfigurationBuilder().Build();

        using var proveedor = new ServiceCollection().AddLecturaMongo(configuracion).BuildServiceProvider();

        Assert.Null(proveedor.GetService<IMongoClient>());
        Assert.Null(proveedor.GetService<IMongoDatabase>());
    }
}
