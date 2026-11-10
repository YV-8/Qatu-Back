using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace qatu_Backend.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddProductFullTextSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE SCHEMA IF NOT EXISTS extensions;");
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent WITH SCHEMA extensions;");

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION public.f_unaccent(text)
                    RETURNS text AS
                $func$
                SELECT extensions.unaccent('extensions.unaccent', $1)
                $func$  LANGUAGE sql IMMUTABLE PARALLEL SAFE;
            """);

            migrationBuilder.Sql("""
                CREATE INDEX IF NOT EXISTS "IX_Products_Search"
                ON "Products"
                USING gin (to_tsvector('spanish', public.f_unaccent("Name" || ' ' || coalesce("Description", ''))));
            """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Products_Search\";");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.f_unaccent(text);");
        }
    }
}
