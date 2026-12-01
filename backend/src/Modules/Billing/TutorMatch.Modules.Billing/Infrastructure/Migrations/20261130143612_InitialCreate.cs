using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TutorMatch.Modules.Billing.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "billing");

            migrationBuilder.CreateTable(
                name: "class_billings",
                schema: "billing",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    class_id = table.Column<long>(type: "bigint", nullable: false),
                    tutor_user_id = table.Column<long>(type: "bigint", nullable: false),
                    student_user_id = table.Column<long>(type: "bigint", nullable: false),
                    subject_id = table.Column<long>(type: "bigint", nullable: false),
                    fee_per_session = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    billing_day = table.Column<int>(type: "int", nullable: true),
                    is_active = table.Column<bool>(type: "bit", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_class_billings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "commissions",
                schema: "billing",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    class_id = table.Column<long>(type: "bigint", nullable: false),
                    tutor_user_id = table.Column<long>(type: "bigint", nullable: false),
                    student_user_id = table.Column<long>(type: "bigint", nullable: false),
                    base_amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    rate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    paid_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    confirmed_by_admin_id = table.Column<long>(type: "bigint", nullable: true),
                    last_reminder_stage = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    policy_name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_commissions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tuition_payments",
                schema: "billing",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    class_id = table.Column<long>(type: "bigint", nullable: false),
                    tutor_user_id = table.Column<long>(type: "bigint", nullable: false),
                    student_user_id = table.Column<long>(type: "bigint", nullable: false),
                    period = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    sessions = table.Column<int>(type: "int", nullable: false),
                    amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    student_confirmed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    paid_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    last_reminder_stage = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tuition_payments", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_class_billings_class_id",
                schema: "billing",
                table: "class_billings",
                column: "class_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_commissions_class_id",
                schema: "billing",
                table: "commissions",
                column: "class_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_commissions_status_due_date",
                schema: "billing",
                table: "commissions",
                columns: new[] { "status", "due_date" });

            migrationBuilder.CreateIndex(
                name: "ix_tuition_payments_class_id_period",
                schema: "billing",
                table: "tuition_payments",
                columns: new[] { "class_id", "period" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tuition_payments_status_due_date",
                schema: "billing",
                table: "tuition_payments",
                columns: new[] { "status", "due_date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "class_billings",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "commissions",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "tuition_payments",
                schema: "billing");
        }
    }
}
