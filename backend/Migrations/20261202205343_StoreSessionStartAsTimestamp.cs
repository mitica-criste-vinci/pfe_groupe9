using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class StoreSessionStartAsTimestamp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Sessions"
                ALTER COLUMN "StartsAtUtc" TYPE timestamp with time zone
                USING ("StartsAtUtc"::timestamp AT TIME ZONE 'Europe/Brussels');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Sessions"
                ALTER COLUMN "StartsAtUtc" TYPE date
                USING (("StartsAtUtc" AT TIME ZONE 'Europe/Brussels')::date);
                """);
        }
    }
}
