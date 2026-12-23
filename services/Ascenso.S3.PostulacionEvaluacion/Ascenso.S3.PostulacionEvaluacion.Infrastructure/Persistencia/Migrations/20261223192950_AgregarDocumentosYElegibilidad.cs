using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarDocumentosYElegibilidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "motivo_no_elegibilidad_json",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "promedio_origen",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "promedio_via_entrada",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "verificada_en_utc",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cargado_en_utc",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "fecha_limite_resubida",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_rechazo",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nombre_archivo_original",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rechazado_en_utc",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "rechazado_por_usuario_id",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "referencia_archivo",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "tamano_bytes",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tipo_mime",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "motivo_no_elegibilidad_json",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones");

            migrationBuilder.DropColumn(
                name: "promedio_origen",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones");

            migrationBuilder.DropColumn(
                name: "promedio_via_entrada",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones");

            migrationBuilder.DropColumn(
                name: "verificada_en_utc",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones");

            migrationBuilder.DropColumn(
                name: "cargado_en_utc",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos");

            migrationBuilder.DropColumn(
                name: "fecha_limite_resubida",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos");

            migrationBuilder.DropColumn(
                name: "motivo_rechazo",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos");

            migrationBuilder.DropColumn(
                name: "nombre_archivo_original",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos");

            migrationBuilder.DropColumn(
                name: "rechazado_en_utc",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos");

            migrationBuilder.DropColumn(
                name: "rechazado_por_usuario_id",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos");

            migrationBuilder.DropColumn(
                name: "referencia_archivo",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos");

            migrationBuilder.DropColumn(
                name: "tamano_bytes",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos");

            migrationBuilder.DropColumn(
                name: "tipo_mime",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos");
        }
    }
}
