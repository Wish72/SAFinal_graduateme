using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAFinal.Server.Migrations
{
    /// <inheritdoc />
    public partial class AddOnStudy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AddOnCurriculumYear",
                table: "AspNetUsers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddOnDepartment",
                table: "AspNetUsers",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddOnType",
                table: "AspNetUsers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AddOnYear",
                table: "AspNetUsers",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MinorRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Department = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ApplicationYear = table.Column<int>(type: "int", nullable: false),
                    MinCredits = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    RuleConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    PendingReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SourceNamesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MinorRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MinorRuleGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MinorRuleId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Min = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MinorRuleGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MinorRuleGroups_MinorRules_MinorRuleId",
                        column: x => x.MinorRuleId,
                        principalTable: "MinorRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MinorRuleItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MinorRuleId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    GroupId = table.Column<int>(type: "int", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MinorRuleItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MinorRuleItems_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MinorRuleItems_MinorRuleGroups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "MinorRuleGroups",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MinorRuleItems_MinorRules_MinorRuleId",
                        column: x => x.MinorRuleId,
                        principalTable: "MinorRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MinorRuleSubstitutions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MinorRuleId = table.Column<int>(type: "int", nullable: false),
                    RequiredItemId = table.Column<int>(type: "int", nullable: false),
                    SubstituteCourseId = table.Column<int>(type: "int", nullable: false),
                    Basis = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MinorRuleSubstitutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MinorRuleSubstitutions_Courses_SubstituteCourseId",
                        column: x => x.SubstituteCourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MinorRuleSubstitutions_MinorRuleItems_RequiredItemId",
                        column: x => x.RequiredItemId,
                        principalTable: "MinorRuleItems",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MinorRuleSubstitutions_MinorRules_MinorRuleId",
                        column: x => x.MinorRuleId,
                        principalTable: "MinorRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MinorRuleGroups_MinorRuleId",
                table: "MinorRuleGroups",
                column: "MinorRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_MinorRuleItems_CourseId",
                table: "MinorRuleItems",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_MinorRuleItems_GroupId",
                table: "MinorRuleItems",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_MinorRuleItems_MinorRuleId",
                table: "MinorRuleItems",
                column: "MinorRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_MinorRules_Department_ApplicationYear",
                table: "MinorRules",
                columns: new[] { "Department", "ApplicationYear" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MinorRuleSubstitutions_MinorRuleId",
                table: "MinorRuleSubstitutions",
                column: "MinorRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_MinorRuleSubstitutions_RequiredItemId",
                table: "MinorRuleSubstitutions",
                column: "RequiredItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MinorRuleSubstitutions_SubstituteCourseId",
                table: "MinorRuleSubstitutions",
                column: "SubstituteCourseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MinorRuleSubstitutions");

            migrationBuilder.DropTable(
                name: "MinorRuleItems");

            migrationBuilder.DropTable(
                name: "MinorRuleGroups");

            migrationBuilder.DropTable(
                name: "MinorRules");

            migrationBuilder.DropColumn(
                name: "AddOnCurriculumYear",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "AddOnDepartment",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "AddOnType",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "AddOnYear",
                table: "AspNetUsers");
        }
    }
}
