using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Guarda una lista de textos como JSON en una columna <c>text</c> (PostgreSQL y SQLite de pruebas). Se usa para las
/// condiciones incumplidas y las consecuencias contempladas (RF-25, HU-25.2).
/// </summary>
internal static class ConversionesListaTexto
{
    private static readonly ValueConverter<IReadOnlyList<string>, string> Convertidor = new(
        lista => JsonSerializer.Serialize(lista, (JsonSerializerOptions?)null),
        json => JsonSerializer.Deserialize<string[]>(json, (JsonSerializerOptions?)null) ?? Array.Empty<string>());

    private static readonly ValueComparer<IReadOnlyList<string>> Comparador = new(
        (a, b) => (a ?? Array.Empty<string>()).SequenceEqual(b ?? Array.Empty<string>()),
        lista => lista.Aggregate(0, (hash, valor) => HashCode.Combine(hash, valor)),
        lista => lista.ToArray());

    public static PropertyBuilder<IReadOnlyList<string>> ComoJson(this PropertyBuilder<IReadOnlyList<string>> propiedad) =>
        propiedad.HasConversion(Convertidor, Comparador);
}
