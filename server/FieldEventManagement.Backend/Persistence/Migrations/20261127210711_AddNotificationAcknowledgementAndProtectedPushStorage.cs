using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FieldEventManagement.Backend.Persistence.Migrations;

/// <inheritdoc />
public partial class AddNotificationAcknowledgementAndProtectedPushStorage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "P256dh",
            table: "PushSubscriptions",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(256)",
            oldMaxLength: 256);

        migrationBuilder.AlterColumn<string>(
            name: "Endpoint",
            table: "PushSubscriptions",
            type: "nvarchar(max)",
            maxLength: 8192,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(2048)",
            oldMaxLength: 2048);

        migrationBuilder.AlterColumn<string>(
            name: "Auth",
            table: "PushSubscriptions",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(256)",
            oldMaxLength: 256);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "AcknowledgementDeadlineUtc",
            table: "OutboxMessages",
            type: "datetimeoffset(7)",
            precision: 7,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "AcknowledgementEligibleAtUtc",
            table: "OutboxMessages",
            type: "datetimeoffset(7)",
            precision: 7,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AcknowledgementDeadlineUtc",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "AcknowledgementEligibleAtUtc",
            table: "OutboxMessages");

        migrationBuilder.AlterColumn<string>(
            name: "P256dh",
            table: "PushSubscriptions",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(1024)",
            oldMaxLength: 1024);

        migrationBuilder.AlterColumn<string>(
            name: "Endpoint",
            table: "PushSubscriptions",
            type: "nvarchar(2048)",
            maxLength: 2048,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldMaxLength: 8192);

        migrationBuilder.AlterColumn<string>(
            name: "Auth",
            table: "PushSubscriptions",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(1024)",
            oldMaxLength: 1024);
    }
}
