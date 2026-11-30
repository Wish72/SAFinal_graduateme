using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAFinal.Server.Migrations
{
    /// <inheritdoc />
    public partial class CourseOfferingUnit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Courses_Name_Credits_Origin",
                table: "Courses");

            migrationBuilder.AddColumn<string>(
                name: "OfferingUnit",
                table: "Courses",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Courses_OfferingUnit_Name_Credits_Origin",
                table: "Courses",
                columns: new[] { "OfferingUnit", "Name", "Credits", "Origin" },
                unique: true);
        }

        /// <summary>
        /// 注意：啟動時的「拆分共用課程」步驟會把同名同學分的課依開課單位複製成多筆，
        /// 之後執行 Down 會因舊的（課名, 學分, 來源）唯一索引衝突而失敗。回復請還原升級前的資料庫備份（design Migration Plan）。
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Courses_OfferingUnit_Name_Credits_Origin",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "OfferingUnit",
                table: "Courses");

            migrationBuilder.CreateIndex(
                name: "IX_Courses_Name_Credits_Origin",
                table: "Courses",
                columns: new[] { "Name", "Credits", "Origin" },
                unique: true);
        }
    }
}
