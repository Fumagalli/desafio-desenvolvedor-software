using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lancamentos.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EstornoDoLancamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EstornoDe",
                table: "lancamentos",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_lancamentos_estorno_de",
                table: "lancamentos",
                column: "EstornoDe",
                unique: true,
                filter: "\"EstornoDe\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_lancamentos_estorno_de",
                table: "lancamentos");

            migrationBuilder.DropColumn(
                name: "EstornoDe",
                table: "lancamentos");
        }
    }
}
