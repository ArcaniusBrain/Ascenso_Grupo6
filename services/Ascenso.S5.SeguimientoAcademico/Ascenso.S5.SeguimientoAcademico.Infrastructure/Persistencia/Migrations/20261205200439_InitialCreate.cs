using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "s5_seguimiento");

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    ConsumerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ProcessedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.ConsumerName, x.EventId });
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    PayloadJson = table.Column<string>(type: "text", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CausationId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ProcessedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "plazos_reporte",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fecha_limite = table.Column<DateOnly>(type: "date", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plazos_reporte", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "referencia_becas",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: true),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    propietario_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencia_becas", x => x.beca_id);
                });

            migrationBuilder.CreateTable(
                name: "referencia_periodos",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencia_periodos", x => x.codigo_periodo);
                });

            migrationBuilder.CreateTable(
                name: "referencia_personas",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_completo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencia_personas", x => x.postulante_id);
                });

            migrationBuilder.CreateTable(
                name: "referencia_universidades",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    via_datos_academicos = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencia_universidades", x => x.universidad_id);
                });

            migrationBuilder.CreateTable(
                name: "registro_decisiones",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_decision = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    tipo_sujeto = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    sujeto_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    propietario_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_rol = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    actor_es_sistema = table.Column<bool>(type: "boolean", nullable: false),
                    ocurrido_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    justificacion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    estado_anterior = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    estado_nuevo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    datos_json = table.Column<string>(type: "text", nullable: true),
                    servicio_origen = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    correlation_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_registro_decisiones", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "reportes_academicos",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    promedio = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    materias_aprobadas = table.Column<int>(type: "integer", nullable: false),
                    materias_reprobadas = table.Column<int>(type: "integer", nullable: false),
                    estado_matricula_original = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    estado_matricula_clasificado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    origen = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    universidad_origen_id = table.Column<Guid>(type: "uuid", nullable: true),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entregado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tardio = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reportes_academicos", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_pendientes",
                schema: "s5_seguimiento",
                table: "outbox_messages",
                columns: new[] { "ProcessedAtUtc", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "ux_plazos_reporte_programa_periodo",
                schema: "s5_seguimiento",
                table: "plazos_reporte",
                columns: new[] { "programa_id", "codigo_periodo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_referencia_becas_programa",
                schema: "s5_seguimiento",
                table: "referencia_becas",
                column: "programa_id");

            migrationBuilder.CreateIndex(
                name: "ix_referencia_becas_propietario",
                schema: "s5_seguimiento",
                table: "referencia_becas",
                column: "propietario_usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_referencia_becas_universidad",
                schema: "s5_seguimiento",
                table: "referencia_becas",
                column: "universidad_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_correlacion",
                schema: "s5_seguimiento",
                table: "registro_decisiones",
                column: "correlation_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_fecha",
                schema: "s5_seguimiento",
                table: "registro_decisiones",
                column: "ocurrido_en_utc");

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_programa",
                schema: "s5_seguimiento",
                table: "registro_decisiones",
                column: "programa_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_propietario",
                schema: "s5_seguimiento",
                table: "registro_decisiones",
                column: "propietario_usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_sujeto",
                schema: "s5_seguimiento",
                table: "registro_decisiones",
                columns: new[] { "tipo_sujeto", "sujeto_id" });

            migrationBuilder.CreateIndex(
                name: "ix_reportes_academicos_beca",
                schema: "s5_seguimiento",
                table: "reportes_academicos",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_reportes_academicos_tardio_periodo",
                schema: "s5_seguimiento",
                table: "reportes_academicos",
                columns: new[] { "tardio", "codigo_periodo" });

            // RF-35 (ADR-12): registro_decisiones append-only en el motor.
            migrationBuilder.Sql(
                Ascenso.Messaging.Outbox.RegistroDecisionSqlAppendOnly.GenerarSqlPostgreSql(
                    SeguimientoDbContext.Schema));

            // HU-24.2 Escenario 5: ningún reporte académico se edita ni elimina (design.md §3).
            migrationBuilder.Sql(SqlInmutabilidadReportes.GenerarSqlPostgreSql(SeguimientoDbContext.Schema));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                $"DROP FUNCTION IF EXISTS \"{SeguimientoDbContext.Schema}\".impedir_modificacion_reportes_academicos() CASCADE;");

            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "plazos_reporte",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "referencia_becas",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "referencia_periodos",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "referencia_personas",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "referencia_universidades",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "registro_decisiones",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "reportes_academicos",
                schema: "s5_seguimiento");
        }
    }
}
