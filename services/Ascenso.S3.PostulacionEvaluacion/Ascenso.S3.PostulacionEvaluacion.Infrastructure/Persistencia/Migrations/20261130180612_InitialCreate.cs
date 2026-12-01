using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "s3_postulacion_evaluacion");

            migrationBuilder.CreateTable(
                name: "ciclos_postulacion",
                schema: "s3_postulacion_evaluacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fecha_apertura = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_cierre = table.Column<DateOnly>(type: "date", nullable: false),
                    cupo_nuevos = table.Column<int>(type: "integer", nullable: false),
                    publicado = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_publicacion_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    criterios_json = table.Column<string>(type: "jsonb", nullable: true),
                    documentos_json = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ciclos_postulacion", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "s3_postulacion_evaluacion",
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
                schema: "s3_postulacion_evaluacion",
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
                name: "registro_decisiones",
                schema: "s3_postulacion_evaluacion",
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

            migrationBuilder.CreateIndex(
                name: "ix_ciclos_postulacion_programa_periodo",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion",
                columns: new[] { "programa_id", "codigo_periodo" });

            migrationBuilder.CreateIndex(
                name: "ix_ciclos_postulacion_publicado_ventana",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion",
                columns: new[] { "publicado", "fecha_apertura", "fecha_cierre" });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_pendientes",
                schema: "s3_postulacion_evaluacion",
                table: "outbox_messages",
                columns: new[] { "ProcessedAtUtc", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_correlacion",
                schema: "s3_postulacion_evaluacion",
                table: "registro_decisiones",
                column: "correlation_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_fecha",
                schema: "s3_postulacion_evaluacion",
                table: "registro_decisiones",
                column: "ocurrido_en_utc");

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_programa",
                schema: "s3_postulacion_evaluacion",
                table: "registro_decisiones",
                column: "programa_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_propietario",
                schema: "s3_postulacion_evaluacion",
                table: "registro_decisiones",
                column: "propietario_usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_decisiones_sujeto",
                schema: "s3_postulacion_evaluacion",
                table: "registro_decisiones",
                columns: new[] { "tipo_sujeto", "sujeto_id" });

            // Endurecimiento append-only de registro_decisiones en PostgreSQL (RF-35, HU-35.1 Anexo A).
            migrationBuilder.Sql(
                Ascenso.Messaging.Outbox.RegistroDecisionSqlAppendOnly.GenerarSqlPostgreSql(
                    PostulacionEvaluacionDbContext.Schema));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ciclos_postulacion",
                schema: "s3_postulacion_evaluacion");

            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "s3_postulacion_evaluacion");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "s3_postulacion_evaluacion");

            migrationBuilder.DropTable(
                name: "registro_decisiones",
                schema: "s3_postulacion_evaluacion");
        }
    }
}
