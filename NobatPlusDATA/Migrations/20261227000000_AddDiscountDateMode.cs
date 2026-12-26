using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NobatPlusDATA.DataLayer;

namespace NobatPlusDATA.Migrations;

[DbContext(typeof(NobatPlusContext))]
[Migration("20261227000000_AddDiscountDateMode")]
public sealed class AddDiscountDateMode : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<int>("DiscountDateMode", "Discounts", type: "int", nullable: false, defaultValue: 0);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("DiscountDateMode", "Discounts");
}
