using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAFinal.Server.Migrations
{
    /// <inheritdoc />
    public partial class SplitAddOnFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(name: "DoubleMajorCurriculumYear", table: "AspNetUsers", type: "int", nullable: true);
            migrationBuilder.AddColumn<string>(name: "DoubleMajorDepartment", table: "AspNetUsers", type: "nvarchar(40)", maxLength: 40, nullable: true);
            migrationBuilder.AddColumn<int>(name: "DoubleMajorYear", table: "AspNetUsers", type: "int", nullable: true);
            migrationBuilder.AddColumn<string>(name: "MinorDepartment", table: "AspNetUsers", type: "nvarchar(40)", maxLength: 40, nullable: true);
            migrationBuilder.AddColumn<int>(name: "MinorYear", table: "AspNetUsers", type: "int", nullable: true);

            // 舊資料搬移：原本只有一組加修欄位，依 AddOnType 分到雙主修或輔系
            migrationBuilder.Sql(@"
UPDATE AspNetUsers SET DoubleMajorDepartment = AddOnDepartment, DoubleMajorYear = AddOnYear, DoubleMajorCurriculumYear = AddOnCurriculumYear
WHERE AddOnType = N'DoubleMajor' OR AddOnType = N'雙主修';
UPDATE AspNetUsers SET MinorDepartment = AddOnDepartment, MinorYear = AddOnYear
WHERE AddOnType = N'Minor' OR AddOnType = N'輔系';");

            migrationBuilder.DropColumn(name: "AddOnCurriculumYear", table: "AspNetUsers");
            migrationBuilder.DropColumn(name: "AddOnDepartment", table: "AspNetUsers");
            migrationBuilder.DropColumn(name: "AddOnType", table: "AspNetUsers");
            migrationBuilder.DropColumn(name: "AddOnYear", table: "AspNetUsers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(name: "AddOnCurriculumYear", table: "AspNetUsers", type: "int", nullable: true);
            migrationBuilder.AddColumn<string>(name: "AddOnDepartment", table: "AspNetUsers", type: "nvarchar(40)", maxLength: 40, nullable: true);
            migrationBuilder.AddColumn<string>(name: "AddOnType", table: "AspNetUsers", type: "nvarchar(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<int>(name: "AddOnYear", table: "AspNetUsers", type: "int", nullable: true);

            // 舊結構只能存一組：兩者都有時保留雙主修
            migrationBuilder.Sql(@"
UPDATE AspNetUsers SET AddOnType = N'Minor', AddOnDepartment = MinorDepartment, AddOnYear = MinorYear WHERE MinorDepartment IS NOT NULL;
UPDATE AspNetUsers SET AddOnType = N'DoubleMajor', AddOnDepartment = DoubleMajorDepartment, AddOnYear = DoubleMajorYear, AddOnCurriculumYear = DoubleMajorCurriculumYear
WHERE DoubleMajorDepartment IS NOT NULL;");

            migrationBuilder.DropColumn(name: "DoubleMajorCurriculumYear", table: "AspNetUsers");
            migrationBuilder.DropColumn(name: "DoubleMajorDepartment", table: "AspNetUsers");
            migrationBuilder.DropColumn(name: "DoubleMajorYear", table: "AspNetUsers");
            migrationBuilder.DropColumn(name: "MinorDepartment", table: "AspNetUsers");
            migrationBuilder.DropColumn(name: "MinorYear", table: "AspNetUsers");
        }
    }
}
