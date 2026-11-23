using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SAFinal.Server.Migrations
{
    /// <inheritdoc />
    public partial class RestructureCommonRequirements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CommonItemStates",
                columns: table => new
                {
                    StudentId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Value = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: true),
                    DetailJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommonItemStates", x => new { x.StudentId, x.Key });
                    table.CheckConstraint("CK_CommonItemState_Value_NonNegative", "[Value] IS NULL OR [Value] >= 0");
                    table.ForeignKey(
                        name: "FK_CommonItemStates_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GeneralEdRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudentId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Group = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Domain = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CatalogKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Credits = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GeneralEdRecords", x => x.Id);
                    table.CheckConstraint("CK_GeneralEdRecord_Credits_Positive", "[Credits] > 0");
                    table.ForeignKey(
                        name: "FK_GeneralEdRecords_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GeneralEdRecords_StudentId_Name",
                table: "GeneralEdRecords",
                columns: new[] { "StudentId", "Name" },
                unique: true);

            // ── 資料轉移（design Migration Plan 第 2 步），必須在丟掉舊表之前 ──
            // 轉移前的筆數記在 PRINT 輸出（sqlcmd 或 ef --verbose 可見）：英文與深耕的舊紀錄沒有通過方式與類別，無法對應新欄位，不轉移。
            migrationBuilder.Sql("""
                DECLARE @geEnroll int = (SELECT COUNT(*) FROM Enrollments WHERE DeclaredCategory = 'GeneralEd');
                DECLARE @peRec int = (SELECT COUNT(*) FROM StudentThresholdRecords r JOIN ThresholdRequirements t ON t.Id = r.ThresholdRequirementId WHERE t.[Key] = 'physical_ed' AND r.Status = 'Completed');
                DECLARE @enRec int = (SELECT COUNT(*) FROM StudentThresholdRecords r JOIN ThresholdRequirements t ON t.Id = r.ThresholdRequirementId WHERE t.[Key] = 'english');
                DECLARE @sgRec int = (SELECT COUNT(*) FROM StudentThresholdRecords r JOIN ThresholdRequirements t ON t.Id = r.ThresholdRequirementId WHERE t.[Key] = 'service_learning');
                PRINT CONCAT('RestructureCommonRequirements: 通識自填修課 ', @geEnroll, ' 筆、體育已完成紀錄 ', @peRec, ' 筆將轉移；英文 ', @enRec, ' 筆與深耕 ', @sgRec, ' 筆舊紀錄不轉移');
                """);

            // 自填且類別為通識、已通過或修習中的紀錄 → 多元課程（領域未指定）；同學生同課名只留一筆（已通過優先、較新優先）
            migrationBuilder.Sql("""
                ;WITH src AS (
                    SELECT e.StudentId, c.Name, c.Credits, e.Status, e.UpdatedAt,
                           ROW_NUMBER() OVER (PARTITION BY e.StudentId, c.Name
                                              ORDER BY CASE e.Status WHEN 'Passed' THEN 0 ELSE 1 END, e.UpdatedAt DESC, e.Id DESC) AS rn
                    FROM Enrollments e
                    JOIN Courses c ON c.Id = e.CourseId
                    WHERE e.DeclaredCategory = 'GeneralEd' AND c.Origin = 'SelfReported' AND e.Status IN ('Passed', 'InProgress'))
                INSERT INTO GeneralEdRecords (StudentId, [Group], Domain, CatalogKey, Name, Credits, Status, UpdatedAt)
                SELECT StudentId, 'diverse', NULL, NULL, Name, Credits, Status, UpdatedAt FROM src WHERE rn = 1 AND Credits > 0;
                """);

            // 通識類別的自填修課全部移出修課紀錄（未通過與尚未確認的直接刪除）
            migrationBuilder.Sql("DELETE FROM Enrollments WHERE DeclaredCategory = 'GeneralEd';");

            // 體育：每位學生已完成的紀錄數 n（最多 4）→ pe_1～pe_n 已通過
            migrationBuilder.Sql("""
                INSERT INTO CommonItemStates (StudentId, [Key], Status, [Value], DetailJson, UpdatedAt)
                SELECT p.StudentId, 'pe_' + CAST(n.k AS varchar(1)), 'Passed', NULL, NULL, SYSDATETIMEOFFSET()
                FROM (SELECT r.StudentId, COUNT(*) AS cnt
                      FROM StudentThresholdRecords r
                      JOIN ThresholdRequirements t ON t.Id = r.ThresholdRequirementId
                      WHERE t.[Key] = 'physical_ed' AND r.Status = 'Completed'
                      GROUP BY r.StudentId) p
                JOIN (VALUES (1), (2), (3), (4)) n(k) ON n.k <= p.cnt;
                """);

            migrationBuilder.DropTable(
                name: "StudentThresholdRecords");

            migrationBuilder.DropTable(
                name: "ThresholdRequirements");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommonItemStates");

            migrationBuilder.DropTable(
                name: "GeneralEdRecords");

            migrationBuilder.CreateTable(
                name: "ThresholdRequirements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CurriculumVersionId = table.Column<int>(type: "int", nullable: false),
                    Criterion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PendingReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RuleConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    SourceBasis = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TargetValue = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ThresholdRequirements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ThresholdRequirements_CurriculumVersions_CurriculumVersionId",
                        column: x => x.CurriculumVersionId,
                        principalTable: "CurriculumVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentThresholdRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudentId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ThresholdRequirementId = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OccurredOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentThresholdRecords", x => x.Id);
                    table.CheckConstraint("CK_ThresholdRecord_Value_NonNegative", "[Value] IS NULL OR [Value] >= 0");
                    table.ForeignKey(
                        name: "FK_StudentThresholdRecords_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentThresholdRecords_ThresholdRequirements_ThresholdRequirementId",
                        column: x => x.ThresholdRequirementId,
                        principalTable: "ThresholdRequirements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentThresholdRecords_StudentId",
                table: "StudentThresholdRecords",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentThresholdRecords_ThresholdRequirementId",
                table: "StudentThresholdRecords",
                column: "ThresholdRequirementId");

            migrationBuilder.CreateIndex(
                name: "IX_ThresholdRequirements_CurriculumVersionId_Key",
                table: "ThresholdRequirements",
                columns: new[] { "CurriculumVersionId", "Key" },
                unique: true);
        }
    }
}
