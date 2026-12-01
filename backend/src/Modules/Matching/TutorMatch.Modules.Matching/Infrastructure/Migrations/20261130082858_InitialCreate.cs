using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TutorMatch.Modules.Matching.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "matching");

            migrationBuilder.CreateTable(
                name: "ai_matching_logs",
                schema: "matching",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    post_id = table.Column<long>(type: "bigint", nullable: false),
                    student_user_id = table.Column<long>(type: "bigint", nullable: false),
                    tutor_user_id = table.Column<long>(type: "bigint", nullable: false),
                    matching_score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    distance_score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    fee_score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    rating_score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    response_score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    experience_score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_matching_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "class_requests",
                schema: "matching",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_user_id = table.Column<long>(type: "bigint", nullable: false),
                    tutor_user_id = table.Column<long>(type: "bigint", nullable: false),
                    subject_id = table.Column<long>(type: "bigint", nullable: false),
                    message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    proposed_schedule = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    teaching_mode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    proposed_fee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    is_trial = table.Column<bool>(type: "bit", nullable: false),
                    status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    reject_reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    responded_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_class_requests", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "student_posts",
                schema: "matching",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_user_id = table.Column<long>(type: "bigint", nullable: false),
                    subject_id = table.Column<long>(type: "bigint", nullable: false),
                    title = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    preferred_fee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    schedule_note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    grade_level = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    latitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    longitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    teaching_mode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    wants_trial = table.Column<bool>(type: "bit", nullable: false),
                    status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    moderation_note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    expires_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    matched_tutor_user_id = table.Column<long>(type: "bigint", nullable: true),
                    matched_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_posts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tutor_applications",
                schema: "matching",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    post_id = table.Column<long>(type: "bigint", nullable: false),
                    tutor_user_id = table.Column<long>(type: "bigint", nullable: false),
                    message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    proposed_fee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    applied_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    responded_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tutor_applications", x => x.id);
                    table.ForeignKey(
                        name: "fk_tutor_applications_student_posts_post_id",
                        column: x => x.post_id,
                        principalSchema: "matching",
                        principalTable: "student_posts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ai_matching_logs_post_id_created_at",
                schema: "matching",
                table: "ai_matching_logs",
                columns: new[] { "post_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_class_requests_student_user_id_status",
                schema: "matching",
                table: "class_requests",
                columns: new[] { "student_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_class_requests_tutor_user_id_status",
                schema: "matching",
                table: "class_requests",
                columns: new[] { "tutor_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_student_posts_status_subject_id_created_at",
                schema: "matching",
                table: "student_posts",
                columns: new[] { "status", "subject_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_student_posts_student_user_id",
                schema: "matching",
                table: "student_posts",
                column: "student_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_tutor_applications_post_id_tutor_user_id",
                schema: "matching",
                table: "tutor_applications",
                columns: new[] { "post_id", "tutor_user_id" });

            migrationBuilder.CreateIndex(
                name: "ix_tutor_applications_tutor_user_id_status",
                schema: "matching",
                table: "tutor_applications",
                columns: new[] { "tutor_user_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_matching_logs",
                schema: "matching");

            migrationBuilder.DropTable(
                name: "class_requests",
                schema: "matching");

            migrationBuilder.DropTable(
                name: "tutor_applications",
                schema: "matching");

            migrationBuilder.DropTable(
                name: "student_posts",
                schema: "matching");
        }
    }
}
