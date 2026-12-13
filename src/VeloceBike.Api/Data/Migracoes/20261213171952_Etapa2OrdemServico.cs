using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VeloceBike.Api.Data.Migracoes
{
    /// <inheritdoc />
    public partial class Etapa2OrdemServico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrdensServico",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    NumeroOS = table.Column<int>(type: "INTEGER", nullable: false),
                    Ano = table.Column<int>(type: "INTEGER", nullable: false),
                    DataHoraEntrada = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    ClienteId = table.Column<int>(type: "INTEGER", nullable: false),
                    BicicletaId = table.Column<int>(type: "INTEGER", nullable: false),
                    PrevisaoEntrega = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Turno = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    RelatoCliente = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Acessorios = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    ValorTotal = table.Column<decimal>(type: "TEXT", nullable: false),
                    UsuarioId = table.Column<int>(type: "INTEGER", nullable: false),
                    DataHoraStatus = table.Column<DateTime>(type: "TEXT", nullable: false),
                    OrdemServicoOriginalId = table.Column<int>(type: "INTEGER", nullable: true),
                    DataHoraEncerramento = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdensServico", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrdensServico_Bicicletas_BicicletaId",
                        column: x => x.BicicletaId,
                        principalTable: "Bicicletas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdensServico_Clientes_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Clientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdensServico_OrdensServico_OrdemServicoOriginalId",
                        column: x => x.OrdemServicoOriginalId,
                        principalTable: "OrdensServico",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdensServico_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AtribuicoesMecanico",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OrdemServicoId = table.Column<int>(type: "INTEGER", nullable: false),
                    UsuarioId = table.Column<int>(type: "INTEGER", nullable: false),
                    DataAtribuicao = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AtribuicoesMecanico", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AtribuicoesMecanico_OrdensServico_OrdemServicoId",
                        column: x => x.OrdemServicoId,
                        principalTable: "OrdensServico",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AtribuicoesMecanico_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ItensOS",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OrdemServicoId = table.Column<int>(type: "INTEGER", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Descricao = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    Quantidade = table.Column<int>(type: "INTEGER", nullable: false),
                    ValorUnitario = table.Column<decimal>(type: "TEXT", nullable: false),
                    PecaId = table.Column<int>(type: "INTEGER", nullable: true),
                    UsuarioId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItensOS", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItensOS_OrdensServico_OrdemServicoId",
                        column: x => x.OrdemServicoId,
                        principalTable: "OrdensServico",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ItensOS_Pecas_PecaId",
                        column: x => x.PecaId,
                        principalTable: "Pecas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ItensOS_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AtribuicoesMecanico_OrdemServicoId",
                table: "AtribuicoesMecanico",
                column: "OrdemServicoId");

            migrationBuilder.CreateIndex(
                name: "IX_AtribuicoesMecanico_UsuarioId",
                table: "AtribuicoesMecanico",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_ItensOS_OrdemServicoId",
                table: "ItensOS",
                column: "OrdemServicoId");

            migrationBuilder.CreateIndex(
                name: "IX_ItensOS_PecaId",
                table: "ItensOS",
                column: "PecaId");

            migrationBuilder.CreateIndex(
                name: "IX_ItensOS_UsuarioId",
                table: "ItensOS",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdensServico_Ano_NumeroOS",
                table: "OrdensServico",
                columns: new[] { "Ano", "NumeroOS" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrdensServico_BicicletaId",
                table: "OrdensServico",
                column: "BicicletaId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdensServico_ClienteId",
                table: "OrdensServico",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdensServico_OrdemServicoOriginalId",
                table: "OrdensServico",
                column: "OrdemServicoOriginalId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdensServico_UsuarioId",
                table: "OrdensServico",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AtribuicoesMecanico");

            migrationBuilder.DropTable(
                name: "ItensOS");

            migrationBuilder.DropTable(
                name: "OrdensServico");
        }
    }
}
