using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ExpensesTracker.api.Migrations
{
    /// <inheritdoc />
    public partial class AddCardStatementReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cardstatements",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    userid = table.Column<int>(type: "integer", nullable: false),
                    creditcardid = table.Column<int>(type: "integer", nullable: false),
                    closingdate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    duedate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    previousbalance = table.Column<decimal>(type: "numeric", nullable: true),
                    totaldue = table.Column<decimal>(type: "numeric", nullable: true),
                    sourcefilename = table.Column<string>(type: "text", nullable: true),
                    fingerprint = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cardstatements", x => x.id);
                    table.ForeignKey(
                        name: "fk_cardstatements_creditcards_creditcardid",
                        column: x => x.creditcardid,
                        principalTable: "creditcards",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "expensereimbursements",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    userid = table.Column<int>(type: "integer", nullable: false),
                    expenseid = table.Column<int>(type: "integer", nullable: false),
                    participantname = table.Column<string>(type: "text", nullable: false),
                    amount = table.Column<decimal>(type: "numeric", nullable: false),
                    receivedat = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    historicalundated = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expensereimbursements", x => x.id);
                    table.ForeignKey(
                        name: "fk_expensereimbursements_expenses_expenseid",
                        column: x => x.expenseid,
                        principalTable: "expenses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "expenseshares",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    userid = table.Column<int>(type: "integer", nullable: false),
                    expenseid = table.Column<int>(type: "integer", nullable: false),
                    participantname = table.Column<string>(type: "text", nullable: false),
                    agreedamount = table.Column<decimal>(type: "numeric", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expenseshares", x => x.id);
                    table.ForeignKey(
                        name: "fk_expenseshares_expenses_expenseid",
                        column: x => x.expenseid,
                        principalTable: "expenses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cardstatementlines",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    statementid = table.Column<int>(type: "integer", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    transactiondate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    amount = table.Column<decimal>(type: "numeric", nullable: false),
                    installmentnumber = table.Column<int>(type: "integer", nullable: true),
                    installmentcount = table.Column<int>(type: "integer", nullable: true),
                    coupon = table.Column<string>(type: "text", nullable: true),
                    fingerprint = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cardstatementlines", x => x.id);
                    table.ForeignKey(
                        name: "fk_cardstatementlines_cardstatements_statementid",
                        column: x => x.statementid,
                        principalTable: "cardstatements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cardstatementlineallocations",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    statementlineid = table.Column<int>(type: "integer", nullable: false),
                    expenseid = table.Column<int>(type: "integer", nullable: true),
                    pagocuotaid = table.Column<int>(type: "integer", nullable: true),
                    amount = table.Column<decimal>(type: "numeric", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cardstatementlineallocations", x => x.id);
                    table.ForeignKey(
                        name: "fk_cardstatementlineallocations_cardstatementlines_statementli~",
                        column: x => x.statementlineid,
                        principalTable: "cardstatementlines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_cardstatementlineallocations_expenses_expenseid",
                        column: x => x.expenseid,
                        principalTable: "expenses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cardstatementlineallocations_pagoscuotas_pagocuotaid",
                        column: x => x.pagocuotaid,
                        principalTable: "pagoscuotas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cardstatementlineallocations_expenseid",
                table: "cardstatementlineallocations",
                column: "expenseid",
                unique: true,
                filter: "expenseid IS NOT NULL AND pagocuotaid IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_cardstatementlineallocations_pagocuotaid",
                table: "cardstatementlineallocations",
                column: "pagocuotaid",
                unique: true,
                filter: "pagocuotaid IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_cardstatementlineallocations_statementlineid",
                table: "cardstatementlineallocations",
                column: "statementlineid");

            migrationBuilder.CreateIndex(
                name: "ix_cardstatementlines_statementid_fingerprint",
                table: "cardstatementlines",
                columns: new[] { "statementid", "fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cardstatements_creditcardid",
                table: "cardstatements",
                column: "creditcardid");

            migrationBuilder.CreateIndex(
                name: "ix_cardstatements_userid_creditcardid_closingdate",
                table: "cardstatements",
                columns: new[] { "userid", "creditcardid", "closingdate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_expensereimbursements_expenseid",
                table: "expensereimbursements",
                column: "expenseid");

            migrationBuilder.CreateIndex(
                name: "ix_expensereimbursements_userid_receivedat",
                table: "expensereimbursements",
                columns: new[] { "userid", "receivedat" });

            migrationBuilder.CreateIndex(
                name: "ix_expenseshares_expenseid_participantname",
                table: "expenseshares",
                columns: new[] { "expenseid", "participantname" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cardstatementlineallocations");

            migrationBuilder.DropTable(
                name: "expensereimbursements");

            migrationBuilder.DropTable(
                name: "expenseshares");

            migrationBuilder.DropTable(
                name: "cardstatementlines");

            migrationBuilder.DropTable(
                name: "cardstatements");
        }
    }
}
