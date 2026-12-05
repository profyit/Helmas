using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FieldEventManagement.Backend.Persistence.SqliteMigrations;

/// <inheritdoc />
public partial class InitialStandaloneSqlite : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                PasswordHash = table.Column<string>(type: "TEXT", nullable: true),
                SecurityStamp = table.Column<string>(type: "TEXT", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumber = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                LockoutEnd = table.Column<long>(type: "INTEGER", precision: 7, nullable: true),
                LockoutEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                AccessFailedCount = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AssignmentRequestStatuses",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentRequestStatuses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditActorTypes",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditActorTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "CommandResultCodes",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CommandResultCodes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventActions",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventActions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventCommandKinds",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventCommandKinds", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventPriorities",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventPriorities", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventSources",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false, collation: "BINARY"),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventSources", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EventStatuses",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventStatuses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NotificationDeliveryStages",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationDeliveryStages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NotificationKinds",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationKinds", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OpenIddictApplications",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                ApplicationType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                ClientId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                ClientSecret = table.Column<string>(type: "TEXT", nullable: true),
                ClientType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                ConcurrencyToken = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                ConsentType = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                DisplayName = table.Column<string>(type: "TEXT", nullable: true),
                DisplayNames = table.Column<string>(type: "TEXT", nullable: true),
                JsonWebKeySet = table.Column<string>(type: "TEXT", nullable: true),
                Permissions = table.Column<string>(type: "TEXT", nullable: true),
                PostLogoutRedirectUris = table.Column<string>(type: "TEXT", nullable: true),
                Properties = table.Column<string>(type: "TEXT", nullable: true),
                RedirectUris = table.Column<string>(type: "TEXT", nullable: true),
                Requirements = table.Column<string>(type: "TEXT", nullable: true),
                Settings = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OpenIddictApplications", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OpenIddictScopes",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                ConcurrencyToken = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                Description = table.Column<string>(type: "TEXT", nullable: true),
                Descriptions = table.Column<string>(type: "TEXT", nullable: true),
                DisplayName = table.Column<string>(type: "TEXT", nullable: true),
                DisplayNames = table.Column<string>(type: "TEXT", nullable: true),
                Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                Properties = table.Column<string>(type: "TEXT", nullable: true),
                Resources = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OpenIddictScopes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxStages",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxStages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxWorkKinds",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxWorkKinds", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                RoleId = table.Column<string>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                ProviderKey = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                ProviderDisplayName = table.Column<string>(type: "TEXT", nullable: true),
                UserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                RoleId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                LoginProvider = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PushSubscriptions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                DeviceId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Endpoint = table.Column<string>(type: "TEXT", maxLength: 8192, nullable: false),
                EndpointHash = table.Column<string>(type: "TEXT", unicode: false, maxLength: 64, nullable: false, collation: "BINARY"),
                P256dh = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: false),
                Auth = table.Column<string>(type: "TEXT", maxLength: 1024, nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                UpdatedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PushSubscriptions", x => x.Id);
                table.UniqueConstraint("AK_PushSubscriptions_Id_UserId", x => new { x.Id, x.UserId });
                table.ForeignKey(
                    name: "FK_PushSubscriptions_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CommandReceipts",
            columns: table => new
            {
                ActorUserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                OperationId = table.Column<Guid>(type: "TEXT", nullable: false),
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                CommandKind = table.Column<int>(type: "INTEGER", nullable: false),
                TargetId = table.Column<Guid>(type: "TEXT", nullable: false),
                RequestHash = table.Column<string>(type: "TEXT", unicode: false, maxLength: 64, nullable: false),
                ResultId = table.Column<Guid>(type: "TEXT", nullable: true),
                ResultCode = table.Column<int>(type: "INTEGER", nullable: false),
                CompletedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CommandReceipts", x => new { x.ActorUserId, x.OperationId });
                table.UniqueConstraint("AK_CommandReceipts_Id", x => x.Id);
                table.ForeignKey(
                    name: "FK_CommandReceipts_AspNetUsers_ActorUserId",
                    column: x => x.ActorUserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CommandReceipts_CommandResultCodes_ResultCode",
                    column: x => x.ResultCode,
                    principalTable: "CommandResultCodes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CommandReceipts_EventCommandKinds_CommandKind",
                    column: x => x.CommandKind,
                    principalTable: "EventCommandKinds",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Events",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                MessageId = table.Column<Guid>(type: "TEXT", nullable: false),
                SourceId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false, collation: "BINARY"),
                ExternalEventId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false, collation: "BINARY"),
                PayloadHash = table.Column<string>(type: "TEXT", unicode: false, maxLength: 64, nullable: false),
                Type = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                LocationLabel = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                Latitude = table.Column<decimal>(type: "TEXT", precision: 9, scale: 6, nullable: true),
                Longitude = table.Column<decimal>(type: "TEXT", precision: 9, scale: 6, nullable: true),
                Priority = table.Column<int>(type: "INTEGER", nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                AssignedTechnicianId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                OccurredAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                ReceivedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                UpdatedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                Revision = table.Column<long>(type: "INTEGER", nullable: false),
                RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Events", x => x.Id);
                table.CheckConstraint("CK_Events_Assignment", "([Status] = 1 AND [AssignedTechnicianId] IS NULL) OR ([Status] IN (2,3,4,5) AND [AssignedTechnicianId] IS NOT NULL) OR [Status] = 6");
                table.CheckConstraint("CK_Events_Coordinates", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)");
                table.ForeignKey(
                    name: "FK_Events_AspNetUsers_AssignedTechnicianId",
                    column: x => x.AssignedTechnicianId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Events_EventPriorities_Priority",
                    column: x => x.Priority,
                    principalTable: "EventPriorities",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Events_EventSources_SourceId",
                    column: x => x.SourceId,
                    principalTable: "EventSources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Events_EventStatuses_Status",
                    column: x => x.Status,
                    principalTable: "EventStatuses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AgentSourceGrants",
            columns: table => new
            {
                AgentClientId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "BINARY"),
                SourceId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false, collation: "BINARY"),
                ApplicationId = table.Column<string>(type: "TEXT", nullable: false),
                IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentSourceGrants", x => new { x.AgentClientId, x.SourceId });
                table.ForeignKey(
                    name: "FK_AgentSourceGrants_EventSources_SourceId",
                    column: x => x.SourceId,
                    principalTable: "EventSources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AgentSourceGrants_OpenIddictApplications_ApplicationId",
                    column: x => x.ApplicationId,
                    principalTable: "OpenIddictApplications",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OpenIddictAuthorizations",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                ApplicationId = table.Column<string>(type: "TEXT", nullable: true),
                ConcurrencyToken = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                Properties = table.Column<string>(type: "TEXT", nullable: true),
                Scopes = table.Column<string>(type: "TEXT", nullable: true),
                Status = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                Subject = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                Type = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OpenIddictAuthorizations", x => x.Id);
                table.ForeignKey(
                    name: "FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId",
                    column: x => x.ApplicationId,
                    principalTable: "OpenIddictApplications",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "PushSessionBindings",
            columns: table => new
            {
                SubscriptionId = table.Column<Guid>(type: "TEXT", nullable: false),
                SessionId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false, collation: "BINARY"),
                UserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                RevokedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PushSessionBindings", x => new { x.SubscriptionId, x.SessionId });
                table.ForeignKey(
                    name: "FK_PushSessionBindings_PushSubscriptions_SubscriptionId_UserId",
                    columns: x => new { x.SubscriptionId, x.UserId },
                    principalTable: "PushSubscriptions",
                    principalColumns: new[] { "Id", "UserId" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AssignmentRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EventId = table.Column<Guid>(type: "TEXT", nullable: false),
                TechnicianId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                RequestedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                DecidedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true),
                DecidedByUserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AssignmentRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_AssignmentRequests_AspNetUsers_DecidedByUserId",
                    column: x => x.DecidedByUserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AssignmentRequests_AspNetUsers_TechnicianId",
                    column: x => x.TechnicianId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AssignmentRequests_AssignmentRequestStatuses_Status",
                    column: x => x.Status,
                    principalTable: "AssignmentRequestStatuses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AssignmentRequests_Events_EventId",
                    column: x => x.EventId,
                    principalTable: "Events",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EventComments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EventId = table.Column<Guid>(type: "TEXT", nullable: false),
                AuthorUserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Text = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                CreatedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventComments", x => x.Id);
                table.ForeignKey(
                    name: "FK_EventComments_AspNetUsers_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EventComments_Events_EventId",
                    column: x => x.EventId,
                    principalTable: "Events",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EventHistory",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                EventId = table.Column<Guid>(type: "TEXT", nullable: false),
                Action = table.Column<int>(type: "INTEGER", nullable: false),
                OldStatus = table.Column<int>(type: "INTEGER", nullable: true),
                NewStatus = table.Column<int>(type: "INTEGER", nullable: false),
                OldTechnicianId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                NewTechnicianId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                OldPriority = table.Column<int>(type: "INTEGER", nullable: true),
                NewPriority = table.Column<int>(type: "INTEGER", nullable: false),
                ActorType = table.Column<int>(type: "INTEGER", nullable: false),
                ActorId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                CreatedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventHistory", x => x.Id);
                table.ForeignKey(
                    name: "FK_EventHistory_AuditActorTypes_ActorType",
                    column: x => x.ActorType,
                    principalTable: "AuditActorTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EventHistory_EventActions_Action",
                    column: x => x.Action,
                    principalTable: "EventActions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EventHistory_EventPriorities_NewPriority",
                    column: x => x.NewPriority,
                    principalTable: "EventPriorities",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EventHistory_EventPriorities_OldPriority",
                    column: x => x.OldPriority,
                    principalTable: "EventPriorities",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EventHistory_EventStatuses_NewStatus",
                    column: x => x.NewStatus,
                    principalTable: "EventStatuses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EventHistory_EventStatuses_OldStatus",
                    column: x => x.OldStatus,
                    principalTable: "EventStatuses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EventHistory_Events_EventId",
                    column: x => x.EventId,
                    principalTable: "Events",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "UserNotifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                EventId = table.Column<Guid>(type: "TEXT", nullable: true),
                Kind = table.Column<int>(type: "INTEGER", nullable: false),
                CommandReceiptId = table.Column<Guid>(type: "TEXT", nullable: true),
                OperationId = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Message = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                CreatedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                AcknowledgedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true),
                ReadAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserNotifications", x => x.Id);
                table.UniqueConstraint("AK_UserNotifications_Id_UserId", x => new { x.Id, x.UserId });
                table.ForeignKey(
                    name: "FK_UserNotifications_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_UserNotifications_CommandReceipts_CommandReceiptId",
                    column: x => x.CommandReceiptId,
                    principalTable: "CommandReceipts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_UserNotifications_Events_EventId",
                    column: x => x.EventId,
                    principalTable: "Events",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_UserNotifications_NotificationKinds_Kind",
                    column: x => x.Kind,
                    principalTable: "NotificationKinds",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OpenIddictTokens",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                ApplicationId = table.Column<string>(type: "TEXT", nullable: true),
                AuthorizationId = table.Column<string>(type: "TEXT", nullable: true),
                ConcurrencyToken = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                CreationDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                ExpirationDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                Payload = table.Column<string>(type: "TEXT", nullable: true),
                Properties = table.Column<string>(type: "TEXT", nullable: true),
                RedemptionDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                ReferenceId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                Status = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                Subject = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                Type = table.Column<string>(type: "TEXT", maxLength: 150, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OpenIddictTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_OpenIddictTokens_OpenIddictApplications_ApplicationId",
                    column: x => x.ApplicationId,
                    principalTable: "OpenIddictApplications",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId",
                    column: x => x.AuthorizationId,
                    principalTable: "OpenIddictAuthorizations",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "NotificationDeliveries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                NotificationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SubscriptionId = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Stage = table.Column<int>(type: "INTEGER", nullable: false),
                Attempts = table.Column<int>(type: "INTEGER", nullable: false),
                NextAttemptAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                LastErrorCode = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                ProviderAcceptedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true),
                LeaseOwner = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                LeaseExpiresAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true),
                RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationDeliveries", x => x.Id);
                table.CheckConstraint("CK_NotificationDeliveries_Attempts", "[Attempts] >= 0");
                table.ForeignKey(
                    name: "FK_NotificationDeliveries_NotificationDeliveryStages_Stage",
                    column: x => x.Stage,
                    principalTable: "NotificationDeliveryStages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_NotificationDeliveries_PushSubscriptions_SubscriptionId_UserId",
                    columns: x => new { x.SubscriptionId, x.UserId },
                    principalTable: "PushSubscriptions",
                    principalColumns: new[] { "Id", "UserId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_NotificationDeliveries_UserNotifications_NotificationId_UserId",
                    columns: x => new { x.NotificationId, x.UserId },
                    principalTable: "UserNotifications",
                    principalColumns: new[] { "Id", "UserId" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                WorkKind = table.Column<int>(type: "INTEGER", nullable: false),
                NotificationId = table.Column<Guid>(type: "TEXT", nullable: true),
                OperationId = table.Column<Guid>(type: "TEXT", nullable: false),
                Audience = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                PayloadJson = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                Stage = table.Column<int>(type: "INTEGER", nullable: false),
                AcknowledgementEligibleAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true),
                AcknowledgementDeadlineUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true),
                Attempts = table.Column<int>(type: "INTEGER", nullable: false),
                NextAttemptAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: false),
                LeaseOwner = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                LeaseExpiresAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true),
                LastErrorCode = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                ProcessedAtUtc = table.Column<long>(type: "INTEGER", precision: 7, nullable: true),
                RowVersion = table.Column<byte[]>(type: "BLOB", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                table.CheckConstraint("CK_OutboxMessages_Attempts", "[Attempts] >= 0");
                table.CheckConstraint("CK_OutboxMessages_WorkKind", "([WorkKind] = 1 AND [NotificationId] IS NOT NULL) OR ([WorkKind] = 2 AND [NotificationId] IS NULL)");
                table.ForeignKey(
                    name: "FK_OutboxMessages_OutboxStages_Stage",
                    column: x => x.Stage,
                    principalTable: "OutboxStages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OutboxMessages_OutboxWorkKinds_WorkKind",
                    column: x => x.WorkKind,
                    principalTable: "OutboxWorkKinds",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OutboxMessages_UserNotifications_NotificationId",
                    column: x => x.NotificationId,
                    principalTable: "UserNotifications",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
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
            name: "IX_AgentSourceGrants_ApplicationId",
            table: "AgentSourceGrants",
            column: "ApplicationId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentSourceGrants_SourceId",
            table: "AgentSourceGrants",
            column: "SourceId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentRequests_DecidedByUserId",
            table: "AssignmentRequests",
            column: "DecidedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentRequests_EventId_TechnicianId",
            table: "AssignmentRequests",
            columns: new[] { "EventId", "TechnicianId" },
            unique: true,
            filter: "[Status] = 1");

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentRequests_Status_RequestedAtUtc",
            table: "AssignmentRequests",
            columns: new[] { "Status", "RequestedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AssignmentRequests_TechnicianId",
            table: "AssignmentRequests",
            column: "TechnicianId");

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
            name: "IX_CommandReceipts_CommandKind",
            table: "CommandReceipts",
            column: "CommandKind");

        migrationBuilder.CreateIndex(
            name: "IX_CommandReceipts_ResultCode",
            table: "CommandReceipts",
            column: "ResultCode");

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
            name: "IX_EventComments_AuthorUserId",
            table: "EventComments",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_EventComments_EventId_CreatedAtUtc_Id",
            table: "EventComments",
            columns: new[] { "EventId", "CreatedAtUtc", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_EventHistory_Action",
            table: "EventHistory",
            column: "Action");

        migrationBuilder.CreateIndex(
            name: "IX_EventHistory_ActorType",
            table: "EventHistory",
            column: "ActorType");

        migrationBuilder.CreateIndex(
            name: "IX_EventHistory_EventId_CreatedAtUtc_Id",
            table: "EventHistory",
            columns: new[] { "EventId", "CreatedAtUtc", "Id" });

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
            name: "IX_EventPriorities_Code",
            table: "EventPriorities",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Events_AssignedTechnicianId_Status_UpdatedAtUtc",
            table: "Events",
            columns: new[] { "AssignedTechnicianId", "Status", "UpdatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Events_MessageId",
            table: "Events",
            column: "MessageId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Events_Priority",
            table: "Events",
            column: "Priority");

        migrationBuilder.CreateIndex(
            name: "IX_Events_SourceId_ExternalEventId",
            table: "Events",
            columns: new[] { "SourceId", "ExternalEventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Events_Status_UpdatedAtUtc",
            table: "Events",
            columns: new[] { "Status", "UpdatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_EventStatuses_Code",
            table: "EventStatuses",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NotificationDeliveries_NotificationId_SubscriptionId",
            table: "NotificationDeliveries",
            columns: new[] { "NotificationId", "SubscriptionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NotificationDeliveries_NotificationId_UserId",
            table: "NotificationDeliveries",
            columns: new[] { "NotificationId", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_NotificationDeliveries_Stage_NextAttemptAtUtc",
            table: "NotificationDeliveries",
            columns: new[] { "Stage", "NextAttemptAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_NotificationDeliveries_SubscriptionId_UserId",
            table: "NotificationDeliveries",
            columns: new[] { "SubscriptionId", "UserId" });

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
            name: "IX_OpenIddictApplications_ClientId",
            table: "OpenIddictApplications",
            column: "ClientId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type",
            table: "OpenIddictAuthorizations",
            columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictScopes_Name",
            table: "OpenIddictScopes",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictTokens_ApplicationId_Status_Subject_Type",
            table: "OpenIddictTokens",
            columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictTokens_AuthorizationId",
            table: "OpenIddictTokens",
            column: "AuthorizationId");

        migrationBuilder.CreateIndex(
            name: "IX_OpenIddictTokens_ReferenceId",
            table: "OpenIddictTokens",
            column: "ReferenceId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NotificationId",
            table: "OutboxMessages",
            column: "NotificationId",
            unique: true,
            filter: "[NotificationId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Stage_NextAttemptAtUtc_LeaseExpiresAtUtc",
            table: "OutboxMessages",
            columns: new[] { "Stage", "NextAttemptAtUtc", "LeaseExpiresAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_WorkKind",
            table: "OutboxMessages",
            column: "WorkKind");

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

        migrationBuilder.CreateIndex(
            name: "IX_PushSessionBindings_SessionId",
            table: "PushSessionBindings",
            column: "SessionId");

        migrationBuilder.CreateIndex(
            name: "IX_PushSessionBindings_SubscriptionId_UserId",
            table: "PushSessionBindings",
            columns: new[] { "SubscriptionId", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_PushSubscriptions_EndpointHash",
            table: "PushSubscriptions",
            column: "EndpointHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PushSubscriptions_UserId",
            table: "PushSubscriptions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserNotifications_CommandReceiptId_UserId_Kind",
            table: "UserNotifications",
            columns: new[] { "CommandReceiptId", "UserId", "Kind" },
            unique: true,
            filter: "[CommandReceiptId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserNotifications_EventId",
            table: "UserNotifications",
            column: "EventId");

        migrationBuilder.CreateIndex(
            name: "IX_UserNotifications_Kind",
            table: "UserNotifications",
            column: "Kind");

        migrationBuilder.CreateIndex(
            name: "IX_UserNotifications_OperationId_UserId_Kind",
            table: "UserNotifications",
            columns: new[] { "OperationId", "UserId", "Kind" },
            unique: true,
            filter: "[CommandReceiptId] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserNotifications_UserId_CreatedAtUtc_Id",
            table: "UserNotifications",
            columns: new[] { "UserId", "CreatedAtUtc", "Id" });

        // Tracked writes supply a fresh token; bulk lease updates need the same database fence.
        foreach (var table in new[] { "OutboxMessages", "NotificationDeliveries" })
            migrationBuilder.Sql($"""
                CREATE TRIGGER "{table}_AdvanceVersion" AFTER UPDATE ON "{table}"
                WHEN NEW."RowVersion" = OLD."RowVersion"
                BEGIN
                    UPDATE "{table}" SET "RowVersion" = randomblob(8) WHERE "Id" = NEW."Id";
                END;
                """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AgentSourceGrants");

        migrationBuilder.DropTable(
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "AssignmentRequests");

        migrationBuilder.DropTable(
            name: "EventComments");

        migrationBuilder.DropTable(
            name: "EventHistory");

        migrationBuilder.DropTable(
            name: "NotificationDeliveries");

        migrationBuilder.DropTable(
            name: "OpenIddictScopes");

        migrationBuilder.DropTable(
            name: "OpenIddictTokens");

        migrationBuilder.DropTable(
            name: "OutboxMessages");

        migrationBuilder.DropTable(
            name: "PushSessionBindings");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "AssignmentRequestStatuses");

        migrationBuilder.DropTable(
            name: "AuditActorTypes");

        migrationBuilder.DropTable(
            name: "EventActions");

        migrationBuilder.DropTable(
            name: "NotificationDeliveryStages");

        migrationBuilder.DropTable(
            name: "OpenIddictAuthorizations");

        migrationBuilder.DropTable(
            name: "OutboxStages");

        migrationBuilder.DropTable(
            name: "OutboxWorkKinds");

        migrationBuilder.DropTable(
            name: "UserNotifications");

        migrationBuilder.DropTable(
            name: "PushSubscriptions");

        migrationBuilder.DropTable(
            name: "OpenIddictApplications");

        migrationBuilder.DropTable(
            name: "CommandReceipts");

        migrationBuilder.DropTable(
            name: "Events");

        migrationBuilder.DropTable(
            name: "NotificationKinds");

        migrationBuilder.DropTable(
            name: "CommandResultCodes");

        migrationBuilder.DropTable(
            name: "EventCommandKinds");

        migrationBuilder.DropTable(
            name: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "EventPriorities");

        migrationBuilder.DropTable(
            name: "EventSources");

        migrationBuilder.DropTable(
            name: "EventStatuses");
    }
}
