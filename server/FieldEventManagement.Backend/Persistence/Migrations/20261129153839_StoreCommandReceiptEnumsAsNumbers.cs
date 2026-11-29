using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FieldEventManagement.Backend.Persistence.Migrations;

/// <inheritdoc />
public partial class StoreCommandReceiptEnumsAsNumbers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Receipts written before this migration store the enum names, so convert the
        // values before the type change. An unknown name stays NULL and fails the alter.
        migrationBuilder.Sql("""
            UPDATE [CommandReceipts]
            SET [CommandKind] = CASE [CommandKind]
                    WHEN N'Assign' THEN N'1'
                    WHEN N'Reassign' THEN N'2'
                    WHEN N'Transition' THEN N'3'
                    WHEN N'ChangePriority' THEN N'4'
                    WHEN N'AddComment' THEN N'5'
                    WHEN N'CreateRequest' THEN N'6'
                    WHEN N'ApproveRequest' THEN N'7'
                    WHEN N'RejectRequest' THEN N'8'
                    WHEN N'WithdrawRequest' THEN N'9'
                END,
                [ResultCode] = CASE [ResultCode]
                    WHEN N'Completed' THEN N'1'
                END;
            """);

        migrationBuilder.AlterColumn<int>(
            name: "ResultCode",
            table: "CommandReceipts",
            type: "int",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(64)",
            oldMaxLength: 64);

        migrationBuilder.AlterColumn<int>(
            name: "CommandKind",
            table: "CommandReceipts",
            type: "int",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(64)",
            oldMaxLength: 64);

        migrationBuilder.AddCheckConstraint(
            name: "CK_CommandReceipts_CommandKind",
            table: "CommandReceipts",
            sql: "[CommandKind] BETWEEN 1 AND 9");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_CommandReceipts_CommandKind",
            table: "CommandReceipts");

        migrationBuilder.Sql("""
            UPDATE [CommandReceipts]
            SET [CommandKind] = CASE [CommandKind]
                    WHEN 1 THEN N'Assign'
                    WHEN 2 THEN N'Reassign'
                    WHEN 3 THEN N'Transition'
                    WHEN 4 THEN N'ChangePriority'
                    WHEN 5 THEN N'AddComment'
                    WHEN 6 THEN N'CreateRequest'
                    WHEN 7 THEN N'ApproveRequest'
                    WHEN 8 THEN N'RejectRequest'
                    WHEN 9 THEN N'WithdrawRequest'
                END,
                [ResultCode] = CASE [ResultCode]
                    WHEN 1 THEN N'Completed'
                END;
            """);

        migrationBuilder.AlterColumn<string>(
            name: "ResultCode",
            table: "CommandReceipts",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: false,
            oldClrType: typeof(int),
            oldType: "int");

        migrationBuilder.AlterColumn<string>(
            name: "CommandKind",
            table: "CommandReceipts",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: false,
            oldClrType: typeof(int),
            oldType: "int");
    }
}
