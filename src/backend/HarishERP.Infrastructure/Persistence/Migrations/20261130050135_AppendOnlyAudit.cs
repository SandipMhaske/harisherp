using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HarishERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AppendOnlyAudit : Migration
    {
        private const string Guard = """
            CREATE OR ALTER TRIGGER [dbo].[AuditLogs_NoModify] ON [dbo].[AuditLogs]
            AFTER UPDATE, DELETE
            AS
            BEGIN
                SET NOCOUNT ON;
                IF ISNULL(CAST(SESSION_CONTEXT(N'HarishERP.AuditMaintenance') AS nvarchar(8)), N'0') <> N'1'
                BEGIN
                    THROW 50001, N'Tenant audit rows are append-only; use sp_PruneAuditLogs for retention.', 1;
                END
            END;
            """;

        private const string PruneProcedure = """
            CREATE OR ALTER PROCEDURE [dbo].[sp_PruneAuditLogs]
                @OlderThanUtc datetime2,
                @Deleted int OUTPUT
            AS
            BEGIN
                SET NOCOUNT ON;
                EXEC sp_set_session_context @key = N'HarishERP.AuditMaintenance', @value = N'1';
                BEGIN TRY
                    DELETE FROM [dbo].[AuditLogs] WHERE [CreatedAtUtc] < @OlderThanUtc;
                    SET @Deleted = @@ROWCOUNT;
                    EXEC sp_set_session_context @key = N'HarishERP.AuditMaintenance', @value = NULL;
                END TRY
                BEGIN CATCH
                    EXEC sp_set_session_context @key = N'HarishERP.AuditMaintenance', @value = NULL;
                    THROW;
                END CATCH
            END;
            """;

        private static string ToDynamicSql(string sql) => "EXEC(N'" + sql.Replace("'", "''") + "');";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(ToDynamicSql(Guard));
            migrationBuilder.Sql(ToDynamicSql(PruneProcedure));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS [dbo].[sp_PruneAuditLogs];");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[AuditLogs_NoModify];");
        }
    }
}
