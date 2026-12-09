using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kineline.Api.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeSessionAndWaitlistStatuses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Session"
                SET "Status" = CASE lower(trim("Status"))
                    WHEN 'scheduled' THEN 'Scheduled'
                    WHEN 'closed' THEN 'Closed'
                    ELSE 'Cancelled'
                END
                WHERE lower(trim("Status")) IN ('scheduled', 'closed', 'cancelled', 'canceled')
                  AND "Status" NOT IN ('Scheduled', 'Closed', 'Cancelled');

                UPDATE "WaitlistEntry"
                SET "Status" = CASE lower(trim("Status"))
                    WHEN 'registered' THEN 'Registered'
                    WHEN 'accepted' THEN 'Accepted'
                    WHEN 'failed' THEN 'Failed'
                    ELSE 'Canceled'
                END
                WHERE lower(trim("Status")) IN ('registered', 'accepted', 'failed', 'canceled', 'cancelled')
                  AND "Status" NOT IN ('Registered', 'Accepted', 'Failed', 'Canceled');

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Session" WHERE "Status" NOT IN ('Scheduled', 'Closed', 'Cancelled')) THEN
                        RAISE EXCEPTION 'Unrecognized Session.Status value. Resolve it before retrying this migration.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "WaitlistEntry" WHERE "Status" NOT IN ('Registered', 'Accepted', 'Canceled', 'Failed')) THEN
                        RAISE EXCEPTION 'Unrecognized WaitlistEntry.Status value. Resolve it before retrying this migration.';
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Canonical strings are valid in the previous model as well.
        }
    }
}
