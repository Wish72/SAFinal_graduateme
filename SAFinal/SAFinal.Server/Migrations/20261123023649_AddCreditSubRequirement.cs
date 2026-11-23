using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAFinal.Server.Migrations
{
    /// <inheritdoc />
    public partial class AddCreditSubRequirement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CreditSubRequirements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CreditRequirementId = table.Column<int>(type: "int", nullable: false),
                    Domain = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    MinCredits = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CreditSubRequirements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CreditSubRequirements_CreditRequirements_CreditRequirementId",
                        column: x => x.CreditRequirementId,
                        principalTable: "CreditRequirements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CreditSubRequirements_CreditRequirementId_Domain",
                table: "CreditSubRequirements",
                columns: new[] { "CreditRequirementId", "Domain" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CreditSubRequirements");
        }
    }
}
