using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LexBill.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLeadsAndActivityNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "leads",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirmId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContactId = table.Column<Guid>(type: "uuid", nullable: true),
                    LeadStageId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignedAttorneyId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EstimatedValue = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    Source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_leads_AspNetUsers_AssignedAttorneyId",
                        column: x => x.AssignedAttorneyId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_leads_contacts_ContactId",
                        column: x => x.ContactId,
                        principalTable: "contacts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_leads_firms_FirmId",
                        column: x => x.FirmId,
                        principalTable: "firms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_leads_lead_stages_LeadStageId",
                        column: x => x.LeadStageId,
                        principalTable: "lead_stages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "activity_notes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirmId = table.Column<Guid>(type: "uuid", nullable: false),
                    LeadId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_notes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_activity_notes_AspNetUsers_AuthorUserId",
                        column: x => x.AuthorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_activity_notes_firms_FirmId",
                        column: x => x.FirmId,
                        principalTable: "firms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_activity_notes_leads_LeadId",
                        column: x => x.LeadId,
                        principalTable: "leads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_activity_notes_AuthorUserId",
                table: "activity_notes",
                column: "AuthorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_activity_notes_FirmId",
                table: "activity_notes",
                column: "FirmId");

            migrationBuilder.CreateIndex(
                name: "IX_activity_notes_FirmId_LeadId_CreatedAt",
                table: "activity_notes",
                columns: new[] { "FirmId", "LeadId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_activity_notes_LeadId",
                table: "activity_notes",
                column: "LeadId");

            migrationBuilder.CreateIndex(
                name: "IX_leads_AssignedAttorneyId",
                table: "leads",
                column: "AssignedAttorneyId");

            migrationBuilder.CreateIndex(
                name: "IX_leads_ContactId",
                table: "leads",
                column: "ContactId");

            migrationBuilder.CreateIndex(
                name: "IX_leads_FirmId",
                table: "leads",
                column: "FirmId");

            migrationBuilder.CreateIndex(
                name: "IX_leads_FirmId_LeadStageId",
                table: "leads",
                columns: new[] { "FirmId", "LeadStageId" });

            migrationBuilder.CreateIndex(
                name: "IX_leads_LeadStageId",
                table: "leads",
                column: "LeadStageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "activity_notes");

            migrationBuilder.DropTable(
                name: "leads");
        }
    }
}
