using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalAIHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddModelRouter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "model_capabilities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    model_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    capability = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    max_context_tokens = table.Column<int>(type: "integer", nullable: true),
                    cost_per_1k_input_tokens = table.Column<decimal>(type: "numeric(10,6)", precision: 10, scale: 6, nullable: true),
                    cost_per_1k_output_tokens = table.Column<decimal>(type: "numeric(10,6)", precision: 10, scale: 6, nullable: true),
                    avg_latency_ms = table.Column<int>(type: "integer", nullable: true),
                    enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_model_capabilities", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "routing_rules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    task_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    default_provider = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    default_model = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    cloud_allowed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    complexity_threshold_override = table.Column<string>(type: "jsonb", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_routing_rules", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_model_capabilities_provider_model_name_capability",
                table: "model_capabilities",
                columns: new[] { "provider", "model_name", "capability" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_routing_rules_task_type",
                table: "routing_rules",
                column: "task_type",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "model_capabilities");

            migrationBuilder.DropTable(
                name: "routing_rules");
        }
    }
}
