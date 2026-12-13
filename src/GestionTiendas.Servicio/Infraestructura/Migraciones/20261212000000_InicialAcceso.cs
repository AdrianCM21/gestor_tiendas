using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GestionTiendas.Servicio.Infraestructura.Migraciones;

public partial class InicialAcceso : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "empleado",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                telefono = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                activo = table.Column<bool>(type: "boolean", nullable: false),
                creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_empleado", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "rol",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                codigo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                nombre = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_rol", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "usuario",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                empleado_id = table.Column<int>(type: "integer", nullable: false),
                rol_id = table.Column<int>(type: "integer", nullable: false),
                nombre_usuario = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                hash_contrasena = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                activo = table.Column<bool>(type: "boolean", nullable: false),
                creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_usuario", x => x.id);
                table.ForeignKey(
                    name: "fk_usuario_empleado",
                    column: x => x.empleado_id,
                    principalTable: "empleado",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_usuario_rol",
                    column: x => x.rol_id,
                    principalTable: "rol",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sesion",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                usuario_id = table.Column<int>(type: "integer", nullable: false),
                hash_token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expira_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revocada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sesion", x => x.id);
                table.ForeignKey(
                    name: "fk_sesion_usuario",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            table: "rol",
            columns: ["id", "codigo", "nombre"],
            values: new object[,]
            {
                { 1, "gerente", "Gerente" },
                { 2, "vendedor", "Vendedor" }
            });

        migrationBuilder.CreateIndex(
            name: "uq_rol_codigo",
            table: "rol",
            column: "codigo",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sesion_usuario_id",
            table: "sesion",
            column: "usuario_id");

        migrationBuilder.CreateIndex(
            name: "uq_sesion_hash_token",
            table: "sesion",
            column: "hash_token",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_usuario_rol_id",
            table: "usuario",
            column: "rol_id");

        migrationBuilder.CreateIndex(
            name: "uq_usuario_empleado_id",
            table: "usuario",
            column: "empleado_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "uq_usuario_nombre_usuario",
            table: "usuario",
            column: "nombre_usuario",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "sesion");
        migrationBuilder.DropTable(name: "usuario");
        migrationBuilder.DropTable(name: "empleado");
        migrationBuilder.DropTable(name: "rol");
    }
}

