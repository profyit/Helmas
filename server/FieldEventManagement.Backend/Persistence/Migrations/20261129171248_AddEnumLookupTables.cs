using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FieldEventManagement.Backend.Persistence.Migrations;

/// <inheritdoc />
public partial class AddEnumLookupTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_UserNotifications_Kind",
            table: "UserNotifications");

        migrationBuilder.DropCheckConstraint(
            name: "CK_OutboxMessages_Stage",
            table: "OutboxMessages");

        migrationBuilder.DropCheckConstraint(
            name: "CK_NotificationDeliveries_Stage",
            table: "NotificationDeliveries");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Events_State",
            table: "Events");

        migrationBuilder.DropCheckConstraint(
            name: "CK_CommandReceipts_CommandKind",
            table: "CommandReceipts");

        migrationBuilder.DropCheckConstraint(
            name: "CK_AssignmentRequests_Status",
            table: "AssignmentRequests");

        migrationBuilder.CreateTable(
            name: "AssignmentRequestStatuses",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentRequestStatuses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditActorTypes",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditActorTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CommandResultCodes",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CommandResultCodes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventActions",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventActions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventCommandKinds",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventCommandKinds", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventPriorities",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventPriorities", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventStatuses",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventStatuses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NotificationDeliveryStages",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationDeliveryStages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NotificationKinds",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationKinds", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxStages",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxStages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxWorkKinds",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxWorkKinds", x => x.Id);
            });

        migrationBuilder.InsertData(
            table: "AssignmentRequestStatuses",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "Pending", "Pending" },
                { 2, "Approved", "Approved" },
                { 3, "Rejected", "Rejected" },
                { 4, "Withdrawn", "Withdrawn" }
            });

        migrationBuilder.InsertData(
            table: "AuditActorTypes",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "Machine", "Machine" },
                { 2, "Human", "Human" }
            });

        migrationBuilder.InsertData(
            table: "CommandResultCodes",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[] { 1, "Completed", "Completed" });

        migrationBuilder.InsertData(
            table: "EventActions",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "Created", "Created" },
                { 2, "Assign", "Assign" },
                { 3, "Reassign", "Reassign" },
                { 4, "Start", "Start" },
                { 5, "Wait", "Wait" },
                { 6, "Resume", "Resume" },
                { 7, "Close", "Close" },
                { 8, "Cancel", "Cancel" },
                { 9, "ChangePriority", "ChangePriority" },
                { 10, "AddComment", "AddComment" },
                { 11, "RequestCreated", "RequestCreated" },
                { 12, "RequestApproved", "RequestApproved" },
                { 13, "RequestRejected", "RequestRejected" },
                { 14, "RequestWithdrawn", "RequestWithdrawn" }
            });

        migrationBuilder.InsertData(
            table: "EventCommandKinds",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "Assign", "Assign" },
                { 2, "Reassign", "Reassign" },
                { 3, "Transition", "Transition" },
                { 4, "ChangePriority", "ChangePriority" },
                { 5, "AddComment", "AddComment" },
                { 6, "CreateRequest", "CreateRequest" },
                { 7, "ApproveRequest", "ApproveRequest" },
                { 8, "RejectRequest", "RejectRequest" },
                { 9, "WithdrawRequest", "WithdrawRequest" }
            });

        migrationBuilder.InsertData(
            table: "EventPriorities",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "Low", "Low" },
                { 2, "Normal", "Normal" },
                { 3, "High", "High" },
                { 4, "Critical", "Critical" }
            });

        migrationBuilder.InsertData(
            table: "EventStatuses",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "New", "New" },
                { 2, "Assigned", "Assigned" },
                { 3, "InProgress", "InProgress" },
                { 4, "Waiting", "Waiting" },
                { 5, "Closed", "Closed" },
                { 6, "Cancelled", "Cancelled" }
            });

        migrationBuilder.InsertData(
            table: "NotificationDeliveryStages",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "Pending", "Pending" },
                { 2, "Processing", "Processing" },
                { 3, "Sent", "Sent" },
                { 4, "Disabled", "Disabled" },
                { 5, "Failed", "Failed" }
            });

        migrationBuilder.InsertData(
            table: "NotificationKinds",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "EventCreated", "EventCreated" },
                { 2, "AssignmentChanged", "AssignmentChanged" },
                { 3, "StatusChanged", "StatusChanged" },
                { 4, "AssignmentRequested", "AssignmentRequested" },
                { 5, "CommentAdded", "CommentAdded" },
                { 6, "RequestDecided", "RequestDecided" },
                { 7, "PriorityChanged", "PriorityChanged" },
                { 8, "EventRemoved", "EventRemoved" }
            });

        migrationBuilder.InsertData(
            table: "OutboxStages",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "Pending", "Pending" },
                { 2, "Processing", "Processing" },
                { 3, "AwaitingAcknowledgement", "AwaitingAcknowledgement" },
                { 4, "PushPending", "PushPending" },
                { 5, "Completed", "Completed" },
                { 6, "DeadLetter", "DeadLetter" }
            });

        migrationBuilder.InsertData(
            table: "OutboxWorkKinds",
            columns: new[] { "Id", "Code", "DisplayName" },
            values: new object[,]
            {
                { 1, "NotificationDelivery", "NotificationDelivery" },
                { 2, "LiveInvalidation", "LiveInvalidation" }
            });

        migrationBuilder.CreateIndex(
            name: "IX_UserNotifications_Kind",
            table: "UserNotifications",
            column: "Kind");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_WorkKind",
            table: "OutboxMessages",
            column: "WorkKind");

        migrationBuilder.AddCheckConstraint(
            name: "CK_OutboxMessages_Attempts",
            table: "OutboxMessages",
            sql: "[Attempts] >= 0");

        migrationBuilder.AddCheckConstraint(
            name: "CK_NotificationDeliveries_Attempts",
            table: "NotificationDeliveries",
            sql: "[Attempts] >= 0");

        migrationBuilder.CreateIndex(
            name: "IX_Events_Priority",
            table: "Events",
            column: "Priority");

        migrationBuilder.CreateIndex(
            name: "IX_EventHistory_Action",
            table: "EventHistory",
            column: "Action");

        migrationBuilder.CreateIndex(
            name: "IX_EventHistory_ActorType",
            table: "EventHistory",
            column: "ActorType");

        migrationBuilder.CreateIndex(
            name: "IX_EventHistory_NewPriority",
            table: "EventHistory",
            column: "NewPriority");

        migrationBuilder.CreateIndex(
            name: "IX_EventHistory_NewStatus",
            table: "EventHistory",
            column: "NewStatus");

        migrationBuilder.CreateIndex(
            name: "IX_EventHistory_OldPriority",
            table: "EventHistory",
            column: "OldPriority");

        migrationBuilder.CreateIndex(
            name: "IX_EventHistory_OldStatus",
            table: "EventHistory",
            column: "OldStatus");

        migrationBuilder.CreateIndex(
            name: "IX_CommandReceipts_CommandKind",
            table: "CommandReceipts",
            column: "CommandKind");

        migrationBuilder.CreateIndex(
            name: "IX_CommandReceipts_ResultCode",
            table: "CommandReceipts",
            column: "ResultCode");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentRequestStatuses_Code",
            table: "AssignmentRequestStatuses",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AuditActorTypes_Code",
            table: "AuditActorTypes",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CommandResultCodes_Code",
            table: "CommandResultCodes",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EventActions_Code",
            table: "EventActions",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EventCommandKinds_Code",
            table: "EventCommandKinds",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EventPriorities_Code",
            table: "EventPriorities",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EventStatuses_Code",
            table: "EventStatuses",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NotificationDeliveryStages_Code",
            table: "NotificationDeliveryStages",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NotificationKinds_Code",
            table: "NotificationKinds",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxStages_Code",
            table: "OutboxStages",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxWorkKinds_Code",
            table: "OutboxWorkKinds",
            column: "Code",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_AssignmentRequests_AssignmentRequestStatuses_Status",
            table: "AssignmentRequests",
            column: "Status",
            principalTable: "AssignmentRequestStatuses",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CommandReceipts_CommandResultCodes_ResultCode",
            table: "CommandReceipts",
            column: "ResultCode",
            principalTable: "CommandResultCodes",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CommandReceipts_EventCommandKinds_CommandKind",
            table: "CommandReceipts",
            column: "CommandKind",
            principalTable: "EventCommandKinds",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EventHistory_AuditActorTypes_ActorType",
            table: "EventHistory",
            column: "ActorType",
            principalTable: "AuditActorTypes",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EventHistory_EventActions_Action",
            table: "EventHistory",
            column: "Action",
            principalTable: "EventActions",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EventHistory_EventPriorities_NewPriority",
            table: "EventHistory",
            column: "NewPriority",
            principalTable: "EventPriorities",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EventHistory_EventPriorities_OldPriority",
            table: "EventHistory",
            column: "OldPriority",
            principalTable: "EventPriorities",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EventHistory_EventStatuses_NewStatus",
            table: "EventHistory",
            column: "NewStatus",
            principalTable: "EventStatuses",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EventHistory_EventStatuses_OldStatus",
            table: "EventHistory",
            column: "OldStatus",
            principalTable: "EventStatuses",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Events_EventPriorities_Priority",
            table: "Events",
            column: "Priority",
            principalTable: "EventPriorities",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Events_EventStatuses_Status",
            table: "Events",
            column: "Status",
            principalTable: "EventStatuses",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_NotificationDeliveries_NotificationDeliveryStages_Stage",
            table: "NotificationDeliveries",
            column: "Stage",
            principalTable: "NotificationDeliveryStages",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_OutboxMessages_OutboxStages_Stage",
            table: "OutboxMessages",
            column: "Stage",
            principalTable: "OutboxStages",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_OutboxMessages_OutboxWorkKinds_WorkKind",
            table: "OutboxMessages",
            column: "WorkKind",
            principalTable: "OutboxWorkKinds",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_UserNotifications_NotificationKinds_Kind",
            table: "UserNotifications",
            column: "Kind",
            principalTable: "NotificationKinds",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AssignmentRequests_AssignmentRequestStatuses_Status",
            table: "AssignmentRequests");

        migrationBuilder.DropForeignKey(
            name: "FK_CommandReceipts_CommandResultCodes_ResultCode",
            table: "CommandReceipts");

        migrationBuilder.DropForeignKey(
            name: "FK_CommandReceipts_EventCommandKinds_CommandKind",
            table: "CommandReceipts");

        migrationBuilder.DropForeignKey(
            name: "FK_EventHistory_AuditActorTypes_ActorType",
            table: "EventHistory");

        migrationBuilder.DropForeignKey(
            name: "FK_EventHistory_EventActions_Action",
            table: "EventHistory");

        migrationBuilder.DropForeignKey(
            name: "FK_EventHistory_EventPriorities_NewPriority",
            table: "EventHistory");

        migrationBuilder.DropForeignKey(
            name: "FK_EventHistory_EventPriorities_OldPriority",
            table: "EventHistory");

        migrationBuilder.DropForeignKey(
            name: "FK_EventHistory_EventStatuses_NewStatus",
            table: "EventHistory");

        migrationBuilder.DropForeignKey(
            name: "FK_EventHistory_EventStatuses_OldStatus",
            table: "EventHistory");

        migrationBuilder.DropForeignKey(
            name: "FK_Events_EventPriorities_Priority",
            table: "Events");

        migrationBuilder.DropForeignKey(
            name: "FK_Events_EventStatuses_Status",
            table: "Events");

        migrationBuilder.DropForeignKey(
            name: "FK_NotificationDeliveries_NotificationDeliveryStages_Stage",
            table: "NotificationDeliveries");

        migrationBuilder.DropForeignKey(
            name: "FK_OutboxMessages_OutboxStages_Stage",
            table: "OutboxMessages");

        migrationBuilder.DropForeignKey(
            name: "FK_OutboxMessages_OutboxWorkKinds_WorkKind",
            table: "OutboxMessages");

        migrationBuilder.DropForeignKey(
            name: "FK_UserNotifications_NotificationKinds_Kind",
            table: "UserNotifications");

        migrationBuilder.DropTable(
            name: "AssignmentRequestStatuses");

        migrationBuilder.DropTable(
            name: "AuditActorTypes");

        migrationBuilder.DropTable(
            name: "CommandResultCodes");

        migrationBuilder.DropTable(
            name: "EventActions");

        migrationBuilder.DropTable(
            name: "EventCommandKinds");

        migrationBuilder.DropTable(
            name: "EventPriorities");

        migrationBuilder.DropTable(
            name: "EventStatuses");

        migrationBuilder.DropTable(
            name: "NotificationDeliveryStages");

        migrationBuilder.DropTable(
            name: "NotificationKinds");

        migrationBuilder.DropTable(
            name: "OutboxStages");

        migrationBuilder.DropTable(
            name: "OutboxWorkKinds");

        migrationBuilder.DropIndex(
            name: "IX_UserNotifications_Kind",
            table: "UserNotifications");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_WorkKind",
            table: "OutboxMessages");

        migrationBuilder.DropCheckConstraint(
            name: "CK_OutboxMessages_Attempts",
            table: "OutboxMessages");

        migrationBuilder.DropCheckConstraint(
            name: "CK_NotificationDeliveries_Attempts",
            table: "NotificationDeliveries");

        migrationBuilder.DropIndex(
            name: "IX_Events_Priority",
            table: "Events");

        migrationBuilder.DropIndex(
            name: "IX_EventHistory_Action",
            table: "EventHistory");

        migrationBuilder.DropIndex(
            name: "IX_EventHistory_ActorType",
            table: "EventHistory");

        migrationBuilder.DropIndex(
            name: "IX_EventHistory_NewPriority",
            table: "EventHistory");

        migrationBuilder.DropIndex(
            name: "IX_EventHistory_NewStatus",
            table: "EventHistory");

        migrationBuilder.DropIndex(
            name: "IX_EventHistory_OldPriority",
            table: "EventHistory");

        migrationBuilder.DropIndex(
            name: "IX_EventHistory_OldStatus",
            table: "EventHistory");

        migrationBuilder.DropIndex(
            name: "IX_CommandReceipts_CommandKind",
            table: "CommandReceipts");

        migrationBuilder.DropIndex(
            name: "IX_CommandReceipts_ResultCode",
            table: "CommandReceipts");

        migrationBuilder.AddCheckConstraint(
            name: "CK_UserNotifications_Kind",
            table: "UserNotifications",
            sql: "[Kind] BETWEEN 1 AND 8");

        migrationBuilder.AddCheckConstraint(
            name: "CK_OutboxMessages_Stage",
            table: "OutboxMessages",
            sql: "[Stage] BETWEEN 1 AND 6 AND [Attempts] >= 0");

        migrationBuilder.AddCheckConstraint(
            name: "CK_NotificationDeliveries_Stage",
            table: "NotificationDeliveries",
            sql: "[Stage] BETWEEN 1 AND 5 AND [Attempts] >= 0");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Events_State",
            table: "Events",
            sql: "[Status] BETWEEN 1 AND 6 AND [Priority] BETWEEN 1 AND 4");

        migrationBuilder.AddCheckConstraint(
            name: "CK_CommandReceipts_CommandKind",
            table: "CommandReceipts",
            sql: "[CommandKind] BETWEEN 1 AND 9");

        migrationBuilder.AddCheckConstraint(
            name: "CK_AssignmentRequests_Status",
            table: "AssignmentRequests",
            sql: "[Status] BETWEEN 1 AND 4");
    }
}
