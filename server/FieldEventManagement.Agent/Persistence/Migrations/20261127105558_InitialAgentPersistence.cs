using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FieldEventManagement.Agent.Persistence.Migrations;

/// <inheritdoc />
public partial class InitialAgentPersistence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IngestionReceipts",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "TEXT", nullable: false),
                SourceId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false, collation: "BINARY"),
                ExternalEventId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false, collation: "BINARY"),
                PayloadHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                AcceptedAtUtc = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IngestionReceipts", x => x.MessageId);
                table.UniqueConstraint("AK_IngestionReceipts_MessageId_SourceId_ExternalEventId", x => new { x.MessageId, x.SourceId, x.ExternalEventId });
                table.CheckConstraint("CK_Receipt_External", "length(ExternalEventId) BETWEEN 1 AND 128 AND ExternalEventId = trim(ExternalEventId)");
                table.CheckConstraint("CK_Receipt_Hash", "length(PayloadHash) = 64");
                table.CheckConstraint("CK_Receipt_Source", "length(SourceId) BETWEEN 1 AND 64 AND SourceId = trim(SourceId)");
            });

        migrationBuilder.CreateTable(
            name: "QueuedEvents",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "TEXT", nullable: false),
                SourceId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false, collation: "BINARY"),
                ExternalEventId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false, collation: "BINARY"),
                PayloadJson = table.Column<string>(type: "TEXT", nullable: false),
                PayloadBytes = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                Attempts = table.Column<int>(type: "INTEGER", nullable: false),
                AcceptedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                NextAttemptAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                LeaseOwner = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                LeaseExpiresAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                DeliveredAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                LastErrorCode = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                Version = table.Column<Guid>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QueuedEvents", x => x.MessageId);
                table.CheckConstraint("CK_Queue_Attempts", "Attempts >= 0");
                table.CheckConstraint("CK_Queue_Lease", "(Status = 2 AND LeaseOwner IS NOT NULL AND LeaseExpiresAtUtc IS NOT NULL) OR (Status <> 2 AND LeaseOwner IS NULL AND LeaseExpiresAtUtc IS NULL)");
                table.CheckConstraint("CK_Queue_Payload", "PayloadBytes > 0 AND PayloadBytes = length(CAST(PayloadJson AS BLOB))");
                table.CheckConstraint("CK_Queue_Status", "Status BETWEEN 1 AND 4");
                table.ForeignKey(
                    name: "FK_QueuedEvents_IngestionReceipts_MessageId_SourceId_ExternalEventId",
                    columns: x => new { x.MessageId, x.SourceId, x.ExternalEventId },
                    principalTable: "IngestionReceipts",
                    principalColumns: ["MessageId", "SourceId", "ExternalEventId"],
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_IngestionReceipts_SourceId_ExternalEventId",
            table: "IngestionReceipts",
            columns: ["SourceId", "ExternalEventId"],
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QueuedEvents_MessageId_SourceId_ExternalEventId",
            table: "QueuedEvents",
            columns: ["MessageId", "SourceId", "ExternalEventId"]);

        migrationBuilder.CreateIndex(
            name: "IX_QueuedEvents_Status_NextAttemptAtUtc_LeaseExpiresAtUtc",
            table: "QueuedEvents",
            columns: ["Status", "NextAttemptAtUtc", "LeaseExpiresAtUtc"]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "QueuedEvents");

        migrationBuilder.DropTable(
            name: "IngestionReceipts");
    }
}
