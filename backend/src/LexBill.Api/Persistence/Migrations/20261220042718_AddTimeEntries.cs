using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LexBill.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTimeEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "time_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirmId = table.Column<Guid>(type: "uuid", nullable: false),
                    MatterId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EntryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    RawHours = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    RoundedHours = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    HourlyRate = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    IsBillable = table.Column<bool>(type: "boolean", nullable: false),
                    TimerStartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TimerStoppedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    InvoiceLineId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_time_entries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_time_entries_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_time_entries_firms_FirmId",
                        column: x => x.FirmId,
                        principalTable: "firms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_time_entries_matters_MatterId",
                        column: x => x.MatterId,
                        principalTable: "matters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_time_entries_active_timer_per_user",
                table: "time_entries",
                columns: new[] { "FirmId", "UserId" },
                unique: true,
                filter: "\"TimerStartedAt\" IS NOT NULL AND \"TimerStoppedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_time_entries_FirmId",
                table: "time_entries",
                column: "FirmId");

            migrationBuilder.CreateIndex(
                name: "IX_time_entries_FirmId_InvoiceLineId",
                table: "time_entries",
                columns: new[] { "FirmId", "InvoiceLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_time_entries_FirmId_MatterId_EntryDate",
                table: "time_entries",
                columns: new[] { "FirmId", "MatterId", "EntryDate" });

            migrationBuilder.CreateIndex(
                name: "IX_time_entries_FirmId_UserId_EntryDate",
                table: "time_entries",
                columns: new[] { "FirmId", "UserId", "EntryDate" });

            migrationBuilder.CreateIndex(
                name: "IX_time_entries_MatterId",
                table: "time_entries",
                column: "MatterId");

            migrationBuilder.CreateIndex(
                name: "IX_time_entries_UserId",
                table: "time_entries",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "time_entries");
        }
    }
}
