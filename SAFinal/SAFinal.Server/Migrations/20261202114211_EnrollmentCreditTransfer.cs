using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAFinal.Server.Migrations
{
    /// <inheritdoc />
    public partial class EnrollmentCreditTransfer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CreditTransfer",
                table: "Enrollments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TransferCourseId",
                table: "Enrollments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TransferCourseId",
                table: "Enrollments",
                column: "TransferCourseId");

            migrationBuilder.AddForeignKey(
                name: "FK_Enrollments_Courses_TransferCourseId",
                table: "Enrollments",
                column: "TransferCourseId",
                principalTable: "Courses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Enrollments_Courses_TransferCourseId",
                table: "Enrollments");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_TransferCourseId",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "CreditTransfer",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "TransferCourseId",
                table: "Enrollments");
        }
    }
}
