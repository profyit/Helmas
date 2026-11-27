using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FieldEventManagement.Backend.Persistence.Migrations;

/// <inheritdoc />
public partial class ScopeWorkflowNotificationsToCommandReceipts : Migration
{
    private static readonly string[] ReceiptNotificationKey = ["CommandReceiptId", "UserId", "Kind"];
    private static readonly string[] LegacyNotificationKey = ["OperationId", "UserId", "Kind"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_UserNotifications_OperationId_UserId_Kind",
            table: "UserNotifications");

        migrationBuilder.AddColumn<Guid>(
            name: "CommandReceiptId",
            table: "UserNotifications",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "Id",
            table: "CommandReceipts",
            type: "uniqueidentifier",
            nullable: false,
            defaultValueSql: "NEWID()");

        migrationBuilder.AddUniqueConstraint(
            name: "AK_CommandReceipts_Id",
            table: "CommandReceipts",
            column: "Id");

        migrationBuilder.CreateIndex(
            name: "IX_UserNotifications_CommandReceiptId_UserId_Kind",
            table: "UserNotifications",
            columns: ReceiptNotificationKey,
            unique: true,
            filter: "[CommandReceiptId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserNotifications_OperationId_UserId_Kind",
            table: "UserNotifications",
            columns: LegacyNotificationKey,
            unique: true,
            filter: "[CommandReceiptId] IS NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_UserNotifications_CommandReceipts_CommandReceiptId",
            table: "UserNotifications",
            column: "CommandReceiptId",
            principalTable: "CommandReceipts",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_UserNotifications_CommandReceipts_CommandReceiptId",
            table: "UserNotifications");

        migrationBuilder.DropIndex(
            name: "IX_UserNotifications_CommandReceiptId_UserId_Kind",
            table: "UserNotifications");

        migrationBuilder.DropIndex(
            name: "IX_UserNotifications_OperationId_UserId_Kind",
            table: "UserNotifications");

        migrationBuilder.DropUniqueConstraint(
            name: "AK_CommandReceipts_Id",
            table: "CommandReceipts");

        migrationBuilder.DropColumn(
            name: "CommandReceiptId",
            table: "UserNotifications");

        migrationBuilder.DropColumn(
            name: "Id",
            table: "CommandReceipts");

        migrationBuilder.CreateIndex(
            name: "IX_UserNotifications_OperationId_UserId_Kind",
            table: "UserNotifications",
            columns: LegacyNotificationKey,
            unique: true);
    }
}
