using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FieldEventManagement.Agent.Persistence.SqlServerMigrations;

/// <inheritdoc />
public partial class InitialAgentSqlServer : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IngestionReceipts",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SourceId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                ExternalEventId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                PayloadHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                AcceptedAtUtc = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IngestionReceipts", x => x.MessageId);
                table.UniqueConstraint("AK_IngestionReceipts_MessageId_SourceId_ExternalEventId", x => new { x.MessageId, x.SourceId, x.ExternalEventId });
                table.CheckConstraint("CK_Receipt_External", "LEN(ExternalEventId) BETWEEN 1 AND 128 AND DATALENGTH(ExternalEventId) = DATALENGTH(TRIM(ExternalEventId))");
                table.CheckConstraint("CK_Receipt_Hash", "LEN(PayloadHash) = 64");
                table.CheckConstraint("CK_Receipt_Source", "LEN(SourceId) BETWEEN 1 AND 64 AND DATALENGTH(SourceId) = DATALENGTH(TRIM(SourceId))");
            });

        migrationBuilder.CreateTable(
            name: "QueueAuditActions",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QueueAuditActions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "QueueStatuses",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QueueStatuses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "QueueAudits",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AtUtc = table.Column<long>(type: "bigint", nullable: false),
                Action = table.Column<int>(type: "int", nullable: false),
                Actor = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                ErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                Attempt = table.Column<int>(type: "int", nullable: false)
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
                table.ForeignKey(
                    name: "FK_QueueAudits_QueueAuditActions_Action",
                    column: x => x.Action,
                    principalTable: "QueueAuditActions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "QueuedEvents",
            columns: table => new
            {
                MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SourceId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                ExternalEventId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                PayloadBytes = table.Column<long>(type: "bigint", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                Attempts = table.Column<int>(type: "int", nullable: false),
                AcceptedAtUtc = table.Column<long>(type: "bigint", nullable: false),
                NextAttemptAtUtc = table.Column<long>(type: "bigint", nullable: false),
                LeaseOwner = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                LeaseExpiresAtUtc = table.Column<long>(type: "bigint", nullable: true),
                DeliveredAtUtc = table.Column<long>(type: "bigint", nullable: true),
                LastErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QueuedEvents", x => x.MessageId);
                table.CheckConstraint("CK_Queue_Attempts", "Attempts >= 0");
                table.CheckConstraint("CK_Queue_Lease", "(Status = 2 AND LeaseOwner IS NOT NULL AND LeaseExpiresAtUtc IS NOT NULL) OR (Status <> 2 AND LeaseOwner IS NULL AND LeaseExpiresAtUtc IS NULL)");
                table.CheckConstraint("CK_Queue_Payload", "PayloadBytes > 0 AND PayloadBytes = DATALENGTH(CONVERT(varchar(max), PayloadJson COLLATE Latin1_General_100_BIN2_UTF8))");
                table.ForeignKey(
                    name: "FK_QueuedEvents_IngestionReceipts_MessageId_SourceId_ExternalEventId",
                    columns: x => new { x.MessageId, x.SourceId, x.ExternalEventId },
                    principalTable: "IngestionReceipts",
                    principalColumns: new[] { "MessageId", "SourceId", "ExternalEventId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_QueuedEvents_QueueStatuses_Status",
                    column: x => x.Status,
                    principalTable: "QueueStatuses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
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
            name: "IX_IngestionReceipts_SourceId_ExternalEventId",
            table: "IngestionReceipts",
            columns: new[] { "SourceId", "ExternalEventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QueueAuditActions_Code",
            table: "QueueAuditActions",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QueueAudits_Action",
            table: "QueueAudits",
            column: "Action");

        migrationBuilder.CreateIndex(
            name: "IX_QueueAudits_MessageId_AtUtc_Id",
            table: "QueueAudits",
            columns: new[] { "MessageId", "AtUtc", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_QueuedEvents_MessageId_SourceId_ExternalEventId",
            table: "QueuedEvents",
            columns: new[] { "MessageId", "SourceId", "ExternalEventId" });

        migrationBuilder.CreateIndex(
            name: "IX_QueuedEvents_Status_NextAttemptAtUtc_LeaseExpiresAtUtc",
            table: "QueuedEvents",
            columns: new[] { "Status", "NextAttemptAtUtc", "LeaseExpiresAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_QueueStatuses_Code",
            table: "QueueStatuses",
            column: "Code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "QueueAudits");

        migrationBuilder.DropTable(
            name: "QueuedEvents");

        migrationBuilder.DropTable(
            name: "QueueAuditActions");

        migrationBuilder.DropTable(
            name: "IngestionReceipts");

        migrationBuilder.DropTable(
            name: "QueueStatuses");
    }
}
