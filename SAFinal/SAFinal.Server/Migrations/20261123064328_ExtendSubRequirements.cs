using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAFinal.Server.Migrations
{
    /// <inheritdoc />
    public partial class ExtendSubRequirements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CreditSubRequirements_CreditRequirementId_Domain",
                table: "CreditSubRequirements");

            migrationBuilder.AlterColumn<decimal>(
                name: "MinCredits",
                table: "CreditSubRequirements",
                type: "decimal(6,1)",
                precision: 6,
                scale: 1,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(6,1)",
                oldPrecision: 6,
                oldScale: 1);

            migrationBuilder.AddColumn<string>(
                name: "Caps",
                table: "CreditSubRequirements",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Domains",
                table: "CreditSubRequirements",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<int>(
                name: "MinCourses",
                table: "CreditSubRequirements",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "CreditSubRequirements",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Pick",
                table: "CreditSubRequirements",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "CountsAsOtherDept",
                table: "CourseCreditRules",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "CourseCreditRules",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            // 既有子條件（單一領域至少 X 學分）轉成新欄位：Name＝<領域>至少、Domains＝[領域]、Pick＝1，已核對版本的資料不會遺失
            migrationBuilder.Sql(
                "UPDATE [CreditSubRequirements] SET [Name] = [Domain] + N'至少', [Domains] = N'[\"' + STRING_ESCAPE([Domain], 'json') + N'\"]', [Pick] = 1");

            migrationBuilder.DropColumn(
                name: "Domain",
                table: "CreditSubRequirements");

            migrationBuilder.CreateIndex(
                name: "IX_CreditSubRequirements_CreditRequirementId_Name",
                table: "CreditSubRequirements",
                columns: new[] { "CreditRequirementId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CreditSubRequirements_CreditRequirementId_Name",
                table: "CreditSubRequirements");

            // 舊結構只能表示單一領域至少 X 學分：門數條件與領域任選無法轉回，先刪除
            migrationBuilder.Sql(
                "DELETE FROM [CreditSubRequirements] WHERE [MinCredits] IS NULL OR [Pick] > 1 OR JSON_VALUE([Domains], '$[1]') IS NOT NULL");

            migrationBuilder.AddColumn<string>(
                name: "Domain",
                table: "CreditSubRequirements",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                "UPDATE [CreditSubRequirements] SET [Domain] = COALESCE(JSON_VALUE([Domains], '$[0]'), [Name])");

            migrationBuilder.DropColumn(
                name: "Caps",
                table: "CreditSubRequirements");

            migrationBuilder.DropColumn(
                name: "Domains",
                table: "CreditSubRequirements");

            migrationBuilder.DropColumn(
                name: "MinCourses",
                table: "CreditSubRequirements");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "CreditSubRequirements");

            migrationBuilder.DropColumn(
                name: "Pick",
                table: "CreditSubRequirements");

            migrationBuilder.DropColumn(
                name: "CountsAsOtherDept",
                table: "CourseCreditRules");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "CourseCreditRules");

            migrationBuilder.AlterColumn<decimal>(
                name: "MinCredits",
                table: "CreditSubRequirements",
                type: "decimal(6,1)",
                precision: 6,
                scale: 1,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(6,1)",
                oldPrecision: 6,
                oldScale: 1,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CreditSubRequirements_CreditRequirementId_Domain",
                table: "CreditSubRequirements",
                columns: new[] { "CreditRequirementId", "Domain" },
                unique: true);
        }
    }
}
