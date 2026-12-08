using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LF.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddScormCourseLaunchSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ScormLaunchPath",
                table: "LFCourses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScormManifestTitle",
                table: "LFCourses",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScormPackageObjectKey",
                table: "LFCourses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ScormLaunchPath",
                table: "LFCourses");

            migrationBuilder.DropColumn(
                name: "ScormManifestTitle",
                table: "LFCourses");

            migrationBuilder.DropColumn(
                name: "ScormPackageObjectKey",
                table: "LFCourses");
        }
    }
}
