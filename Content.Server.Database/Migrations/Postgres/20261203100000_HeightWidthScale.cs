using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Postgres
{
    // EE edit - height
    [DbContext(typeof(PostgresServerDbContext))]
    [Migration("20261203100000_HeightWidthScale")]
    public partial class HeightWidthScale : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<float>(
                name: "height_scale",
                table: "profile",
                type: "real",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "height_scale",
                table: "profile");
        }
    }
}
