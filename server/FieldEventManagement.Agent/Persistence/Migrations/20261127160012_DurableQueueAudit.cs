using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FieldEventManagement.Agent.Persistence.Migrations;

/// <inheritdoc />
public partial class DurableQueueAudit : Migration
{
    private static readonly string[] AuditIndexColumns = ["MessageId", "AtUtc", "Id"];
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "QueueAudits",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                MessageId = table.Column<Guid>(type: "TEXT", nullable: false),
                AtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                Action = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Actor = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                ErrorCode = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                Attempt = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QueueAudits", x => x.Id);
                table.ForeignKey(
                    name: "FK_QueueAudits_IngestionReceipts_MessageId",
                    column: x => x.MessageId,
                    principalTable: "IngestionReceipts",
                    principalColumn: "MessageId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_QueueAudits_MessageId_AtUtc_Id",
            table: "QueueAudits",
            columns: AuditIndexColumns);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "QueueAudits");
    }
}
