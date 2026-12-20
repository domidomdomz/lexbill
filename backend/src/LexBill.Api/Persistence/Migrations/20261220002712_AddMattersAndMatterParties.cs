using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LexBill.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMattersAndMatterParties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "matters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirmId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ClientContactId = table.Column<Guid>(type: "uuid", nullable: false),
                    ResponsibleAttorneyId = table.Column<Guid>(type: "uuid", nullable: true),
                    PracticeAreaId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BillingArrangement = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FlatFeeAmount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    RetainerTarget = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    OpenedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ClosedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_matters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_matters_AspNetUsers_ResponsibleAttorneyId",
                        column: x => x.ResponsibleAttorneyId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_matters_contacts_ClientContactId",
                        column: x => x.ClientContactId,
                        principalTable: "contacts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_matters_firms_FirmId",
                        column: x => x.FirmId,
                        principalTable: "firms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_matters_practice_areas_PracticeAreaId",
                        column: x => x.PracticeAreaId,
                        principalTable: "practice_areas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "matter_parties",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirmId = table.Column<Guid>(type: "uuid", nullable: false),
                    MatterId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContactId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_matter_parties", x => x.Id);
                    table.ForeignKey(
                        name: "FK_matter_parties_contacts_ContactId",
                        column: x => x.ContactId,
                        principalTable: "contacts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_matter_parties_firms_FirmId",
                        column: x => x.FirmId,
                        principalTable: "firms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_matter_parties_matters_MatterId",
                        column: x => x.MatterId,
                        principalTable: "matters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_matter_parties_ContactId",
                table: "matter_parties",
                column: "ContactId");

            migrationBuilder.CreateIndex(
                name: "IX_matter_parties_FirmId",
                table: "matter_parties",
                column: "FirmId");

            migrationBuilder.CreateIndex(
                name: "IX_matter_parties_FirmId_MatterId",
                table: "matter_parties",
                columns: new[] { "FirmId", "MatterId" });

            migrationBuilder.CreateIndex(
                name: "IX_matter_parties_FirmId_Name",
                table: "matter_parties",
                columns: new[] { "FirmId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_matter_parties_MatterId",
                table: "matter_parties",
                column: "MatterId");

            migrationBuilder.CreateIndex(
                name: "IX_matters_ClientContactId",
                table: "matters",
                column: "ClientContactId");

            migrationBuilder.CreateIndex(
                name: "IX_matters_FirmId",
                table: "matters",
                column: "FirmId");

            migrationBuilder.CreateIndex(
                name: "IX_matters_FirmId_Code",
                table: "matters",
                columns: new[] { "FirmId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_matters_PracticeAreaId",
                table: "matters",
                column: "PracticeAreaId");

            migrationBuilder.CreateIndex(
                name: "IX_matters_ResponsibleAttorneyId",
                table: "matters",
                column: "ResponsibleAttorneyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "matter_parties");

            migrationBuilder.DropTable(
                name: "matters");
        }
    }
}
