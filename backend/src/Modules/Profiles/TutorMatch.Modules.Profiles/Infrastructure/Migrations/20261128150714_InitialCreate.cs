using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TutorMatch.Modules.Profiles.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "profile");

            migrationBuilder.CreateTable(
                name: "users",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    account_status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    full_name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    gender = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    birth_date = table.Column<DateOnly>(type: "date", nullable: true),
                    avatar_url = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    latitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    longitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    bio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    is_online = table.Column<bool>(type: "bit", nullable: false),
                    admin_note = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "admin_profiles",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    department = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_admin_profiles", x => x.id);
                    table.ForeignKey(
                        name: "fk_admin_profiles_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "profile",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "kyc_documents",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    document_type = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    file_url = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    file_name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    admin_note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kyc_documents", x => x.id);
                    table.ForeignKey(
                        name: "fk_kyc_documents_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "profile",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "student_profiles",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    grade = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    parent_name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    parent_phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    learning_goal = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    budget_min = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    budget_max = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_profiles", x => x.id);
                    table.ForeignKey(
                        name: "fk_student_profiles_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "profile",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tutor_profiles",
                schema: "profile",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    experience_years = table.Column<int>(type: "int", nullable: false),
                    teaching_fee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    rating_avg = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    total_reviews = table.Column<int>(type: "int", nullable: false),
                    response_rate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    trusted_badge = table.Column<bool>(type: "bit", nullable: false),
                    education_level = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    university = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    major = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    teaching_mode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    is_kyc_verified = table.Column<bool>(type: "bit", nullable: false),
                    kyc_status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    kyc_reject_reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    kyc_submitted_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    kyc_reviewed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tutor_profiles", x => x.id);
                    table.ForeignKey(
                        name: "fk_tutor_profiles_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "profile",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "student_subjects",
                schema: "profile",
                columns: table => new
                {
                    subject_id = table.Column<long>(type: "bigint", nullable: false),
                    student_profile_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_subjects", x => new { x.student_profile_id, x.subject_id });
                    table.ForeignKey(
                        name: "fk_student_subjects_student_profiles_student_profile_id",
                        column: x => x.student_profile_id,
                        principalSchema: "profile",
                        principalTable: "student_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tutor_subjects",
                schema: "profile",
                columns: table => new
                {
                    subject_id = table.Column<long>(type: "bigint", nullable: false),
                    tutor_profile_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tutor_subjects", x => new { x.tutor_profile_id, x.subject_id });
                    table.ForeignKey(
                        name: "fk_tutor_subjects_tutor_profiles_tutor_profile_id",
                        column: x => x.tutor_profile_id,
                        principalSchema: "profile",
                        principalTable: "tutor_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_admin_profiles_user_id",
                schema: "profile",
                table: "admin_profiles",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_kyc_documents_user_id_status",
                schema: "profile",
                table: "kyc_documents",
                columns: new[] { "user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_student_profiles_user_id",
                schema: "profile",
                table: "student_profiles",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tutor_profiles_kyc_status",
                schema: "profile",
                table: "tutor_profiles",
                column: "kyc_status");

            migrationBuilder.CreateIndex(
                name: "ix_tutor_profiles_user_id",
                schema: "profile",
                table: "tutor_profiles",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tutor_subjects_subject_id",
                schema: "profile",
                table: "tutor_subjects",
                column: "subject_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_email",
                schema: "profile",
                table: "users",
                column: "email");

            migrationBuilder.CreateIndex(
                name: "ix_users_role_account_status",
                schema: "profile",
                table: "users",
                columns: new[] { "role", "account_status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "admin_profiles",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "kyc_documents",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "student_subjects",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "tutor_subjects",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "student_profiles",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "tutor_profiles",
                schema: "profile");

            migrationBuilder.DropTable(
                name: "users",
                schema: "profile");
        }
    }
}
