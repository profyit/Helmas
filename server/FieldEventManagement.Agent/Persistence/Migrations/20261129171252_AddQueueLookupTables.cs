using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FieldEventManagement.Agent.Persistence.Migrations;

/// <inheritdoc />
public partial class AddQueueLookupTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_Queue_Status",
            table: "QueuedEvents");

        migrationBuilder.DropCheckConstraint(
            name: "CK_QueueAudits_Action",
            table: "QueueAudits");

        migrationBuilder.CreateTable(
            name: "QueueAuditActions",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QueueAuditActions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "QueueStatuses",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QueueStatuses", x => x.Id);
            });

        migrationBuilder.InsertData(
            table: "QueueAuditActions",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "Claimed", "Claimed" },
                { 2, "RetryScheduled", "RetryScheduled" },
                { 3, "Delivered", "Delivered" },
                { 4, "DeadLettered", "DeadLettered" },
                { 5, "OperatorReplayed", "OperatorReplayed" }
            });

        migrationBuilder.InsertData(
            table: "QueueStatuses",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "Pending", "Pending" },
                { 2, "Processing", "Processing" },
                { 3, "Delivered", "Delivered" },
                { 4, "DeadLetter", "DeadLetter" }
            });

        migrationBuilder.CreateIndex(
            name: "IX_QueueAudits_Action",
            table: "QueueAudits",
            column: "Action");

        migrationBuilder.CreateIndex(
            name: "IX_QueueAuditActions_Code",
            table: "QueueAuditActions",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QueueStatuses_Code",
            table: "QueueStatuses",
            column: "Code",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_QueueAudits_QueueAuditActions_Action",
            table: "QueueAudits",
            column: "Action",
            principalTable: "QueueAuditActions",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_QueuedEvents_QueueStatuses_Status",
            table: "QueuedEvents",
            column: "Status",
            principalTable: "QueueStatuses",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_QueueAudits_QueueAuditActions_Action",
            table: "QueueAudits");

        migrationBuilder.DropForeignKey(
            name: "FK_QueuedEvents_QueueStatuses_Status",
            table: "QueuedEvents");

        migrationBuilder.DropTable(
            name: "QueueAuditActions");

        migrationBuilder.DropTable(
            name: "QueueStatuses");

        migrationBuilder.DropIndex(
            name: "IX_QueueAudits_Action",
            table: "QueueAudits");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Queue_Status",
            table: "QueuedEvents",
            sql: "Status BETWEEN 1 AND 4");

        migrationBuilder.AddCheckConstraint(
            name: "CK_QueueAudits_Action",
            table: "QueueAudits",
            sql: "Action BETWEEN 1 AND 5");
    }
}
