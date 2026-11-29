using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FieldEventManagement.Agent.Persistence.Migrations;

/// <inheritdoc />
public partial class StoreQueueAuditActionsAsNumbers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Audit rows written before this migration store the action names, so convert
        // the values before the type change. An unknown name stays NULL and fails the alter.
        migrationBuilder.Sql("""
            UPDATE [QueueAudits]
            SET [Action] = CASE [Action]
                WHEN 'claimed' THEN 1
                WHEN 'Pending' THEN 2
                WHEN 'Delivered' THEN 3
                WHEN 'dead-letter' THEN 4
                WHEN 'DeadLetter' THEN 4
                WHEN 'operator-replay' THEN 5
            END;
            """);

        migrationBuilder.AlterColumn<int>(
            name: "Action",
            table: "QueueAudits",
            type: "INTEGER",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "TEXT",
            oldMaxLength: 128);

        migrationBuilder.AddCheckConstraint(
            name: "CK_QueueAudits_Action",
            table: "QueueAudits",
            sql: "Action BETWEEN 1 AND 5");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_QueueAudits_Action",
            table: "QueueAudits");

        // Claim-time dead-lettering collapses onto the delivery dead-letter name on rollback.
        migrationBuilder.Sql("""
            UPDATE [QueueAudits]
            SET [Action] = CASE [Action]
                WHEN 1 THEN 'claimed'
                WHEN 2 THEN 'Pending'
                WHEN 3 THEN 'Delivered'
                WHEN 4 THEN 'DeadLetter'
                WHEN 5 THEN 'operator-replay'
            END;
            """);

        migrationBuilder.AlterColumn<string>(
            name: "Action",
            table: "QueueAudits",
            type: "TEXT",
            maxLength: 128,
            nullable: false,
            oldClrType: typeof(int),
            oldType: "INTEGER");
    }
}
