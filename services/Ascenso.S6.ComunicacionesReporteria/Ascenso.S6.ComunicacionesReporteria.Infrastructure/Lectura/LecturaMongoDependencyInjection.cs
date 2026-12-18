using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura;

/// <summary>
/// Registro compartido de la conexión de lectura MongoDB de S6 (ADR-07, DDD D-14).
/// Registra <see cref="IMongoClient"/> y <see cref="IMongoDatabase"/> como singletons solo si
/// <c>LecturaMongo:ConnectionString</c> está configurado; cada proyección registra después sus propios adaptadores.
/// </summary>
public static class LecturaMongoDependencyInjection
{
    public static IServiceCollection AddLecturaMongo(this IServiceCollection services, IConfiguration configuration)
    {
        var seccion = configuration.GetSection(LecturaMongoOptions.SectionName);
        services.Configure<LecturaMongoOptions>(seccion);

        var opciones = seccion.Get<LecturaMongoOptions>() ?? new LecturaMongoOptions();
        if (!opciones.EstaHabilitado)
        {
            return services;
        }

        services.TryAddSingleton<IMongoClient>(sp =>
            new MongoClient(sp.GetRequiredService<IOptions<LecturaMongoOptions>>().Value.ConnectionString));

        services.TryAddSingleton(sp =>
        {
            var valor = sp.GetRequiredService<IOptions<LecturaMongoOptions>>().Value;
            var baseDatos = string.IsNullOrWhiteSpace(valor.Database)
                ? LecturaMongoOptions.BaseDatosPorDefecto
                : valor.Database;
            return sp.GetRequiredService<IMongoClient>().GetDatabase(baseDatos);
        });

        return services;
    }
}
