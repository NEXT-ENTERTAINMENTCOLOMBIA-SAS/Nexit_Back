using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nexit.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CalificacionProveedorPorProyecto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "calificacion",
                table: "proyecto_proveedores",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "calificado_en",
                table: "proyecto_proveedores",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "calificado_por",
                table: "proyecto_proveedores",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_proyecto_proveedores_calificado_por",
                table: "proyecto_proveedores",
                column: "calificado_por");

            migrationBuilder.AddCheckConstraint(
                name: "ck_proyecto_proveedores_calificacion",
                table: "proyecto_proveedores",
                sql: "calificacion IS NULL OR calificacion BETWEEN 1 AND 5");

            migrationBuilder.AddForeignKey(
                name: "fk_proyecto_proveedores_usuarios_calificado_por",
                table: "proyecto_proveedores",
                column: "calificado_por",
                principalTable: "usuarios",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_proyecto_proveedores_usuarios_calificado_por",
                table: "proyecto_proveedores");

            migrationBuilder.DropIndex(
                name: "ix_proyecto_proveedores_calificado_por",
                table: "proyecto_proveedores");

            migrationBuilder.DropCheckConstraint(
                name: "ck_proyecto_proveedores_calificacion",
                table: "proyecto_proveedores");

            migrationBuilder.DropColumn(
                name: "calificacion",
                table: "proyecto_proveedores");

            migrationBuilder.DropColumn(
                name: "calificado_en",
                table: "proyecto_proveedores");

            migrationBuilder.DropColumn(
                name: "calificado_por",
                table: "proyecto_proveedores");
        }
    }
}
