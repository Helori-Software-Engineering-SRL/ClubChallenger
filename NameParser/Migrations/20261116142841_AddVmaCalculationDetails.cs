using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NameParser.Infrastructure.Data;

#nullable disable

namespace NameParser.Migrations
{
	[DbContext(typeof(RaceManagementContext))]
	[Migration("20261116142841_AddVmaCalculationDetails")]
	public partial class AddVmaCalculationDetails : Migration
	{
		protected override void Up(MigrationBuilder migrationBuilder)
		{
			migrationBuilder.AlterColumn<string>(
				name: "Details",
				table: "RecentRaceVmaLogs",
				type: "nvarchar(max)",
				nullable: true,
				oldClrType: typeof(string),
				oldType: "nvarchar(1000)",
				oldMaxLength: 1000,
				oldNullable: true);

			migrationBuilder.AddColumn<string>(
				name: "CalculationDetails",
				table: "RecentRaceVmaLines",
				type: "nvarchar(1000)",
				maxLength: 1000,
				nullable: true);
		}

		protected override void Down(MigrationBuilder migrationBuilder)
		{
			migrationBuilder.DropColumn(
				name: "CalculationDetails",
				table: "RecentRaceVmaLines");

			migrationBuilder.AlterColumn<string>(
				name: "Details",
				table: "RecentRaceVmaLogs",
				type: "nvarchar(1000)",
				maxLength: 1000,
				nullable: true,
				oldClrType: typeof(string),
				oldType: "nvarchar(max)",
				oldNullable: true);
		}
	}
}
