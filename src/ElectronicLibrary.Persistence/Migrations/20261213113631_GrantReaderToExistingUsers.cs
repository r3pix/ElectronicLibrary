using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicLibrary.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GrantReaderToExistingUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Accounts from before Google sign-in have no role, and the asset endpoints now require Reader (or
            // Admin). Every existing account gets Reader, as new accounts do on their first sign-in. The role row is
            // created here too, since RoleSeeder only runs after migrations.
            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM AspNetRoles WHERE NormalizedName = 'READER')
                    INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp)
                    VALUES (CONVERT(nvarchar(450), NEWID()), 'Reader', 'READER', CONVERT(nvarchar(max), NEWID()));

                INSERT INTO AspNetUserRoles (UserId, RoleId)
                SELECT u.Id, r.Id
                FROM AspNetUsers u
                CROSS JOIN AspNetRoles r
                WHERE r.NormalizedName = 'READER'
                  AND NOT EXISTS (SELECT 1 FROM AspNetUserRoles ur WHERE ur.UserId = u.Id AND ur.RoleId = r.Id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Leaves the Reader role and its assignments in place: after this migration they can't be told apart
            // from ones given on purpose.
        }
    }
}
