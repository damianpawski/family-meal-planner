using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MealPlanner.Data.Migrations;

/// <inheritdoc />
public partial class _20261208185101_AccountsFamiliesAndInvites : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "account",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                terms_version = table.Column<string>(type: "text", nullable: false),
                terms_accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                normalized_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                normalized_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                password_hash = table.Column<string>(type: "text", nullable: true),
                security_stamp = table.Column<string>(type: "text", nullable: true),
                concurrency_stamp = table.Column<string>(type: "text", nullable: true),
                phone_number = table.Column<string>(type: "text", nullable: true),
                phone_number_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                lockout_enabled = table.Column<bool>(type: "boolean", nullable: false),
                access_failed_count = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_account", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "family",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                time_zone = table.Column<string>(type: "text", nullable: false),
                change_counter = table.Column<long>(type: "bigint", nullable: false),
                counter = table.Column<long>(type: "bigint", nullable: false),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_family", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "account_claim",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                claim_type = table.Column<string>(type: "text", nullable: true),
                claim_value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_account_claim", x => x.id);
                table.ForeignKey(
                    name: "fk_account_claim_account_user_id",
                    column: x => x.user_id,
                    principalTable: "account",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "account_login",
            columns: table => new
            {
                login_provider = table.Column<string>(type: "text", nullable: false),
                provider_key = table.Column<string>(type: "text", nullable: false),
                provider_display_name = table.Column<string>(type: "text", nullable: true),
                user_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_account_login", x => new { x.login_provider, x.provider_key });
                table.ForeignKey(
                    name: "fk_account_login_account_user_id",
                    column: x => x.user_id,
                    principalTable: "account",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "account_token",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                login_provider = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_account_token", x => new { x.user_id, x.login_provider, x.name });
                table.ForeignKey(
                    name: "fk_account_token_account_user_id",
                    column: x => x.user_id,
                    principalTable: "account",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "invite",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                family_id = table.Column<Guid>(type: "uuid", nullable: false),
                email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                invited_by = table.Column<Guid>(type: "uuid", nullable: true),
                is_owner_invite = table.Column<bool>(type: "boolean", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                counter = table.Column<long>(type: "bigint", nullable: false),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invite", x => x.id);
                table.UniqueConstraint("ak_invite_family_id_id", x => new { x.family_id, x.id });
                table.ForeignKey(
                    name: "fk_invite_family_family_id",
                    column: x => x.family_id,
                    principalTable: "family",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "person",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                family_id = table.Column<Guid>(type: "uuid", nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                display_name = table.Column<string>(type: "text", nullable: false),
                is_owner = table.Column<bool>(type: "boolean", nullable: false),
                counter = table.Column<long>(type: "bigint", nullable: false),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_person", x => x.id);
                table.UniqueConstraint("ak_person_family_id_id", x => new { x.family_id, x.id });
                table.ForeignKey(
                    name: "fk_person_account_account_id",
                    column: x => x.account_id,
                    principalTable: "account",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_person_family_family_id",
                    column: x => x.family_id,
                    principalTable: "family",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "tombstone",
            columns: table => new
            {
                family_id = table.Column<Guid>(type: "uuid", nullable: false),
                entity = table.Column<string>(type: "text", nullable: false),
                id = table.Column<Guid>(type: "uuid", nullable: false),
                counter = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tombstone", x => new { x.family_id, x.entity, x.id });
                table.ForeignKey(
                    name: "fk_tombstone_family_family_id",
                    column: x => x.family_id,
                    principalTable: "family",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_account_normalized_email",
            table: "account",
            column: "normalized_email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_account_normalized_user_name",
            table: "account",
            column: "normalized_user_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_account_claim_user_id",
            table: "account_claim",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_account_login_user_id",
            table: "account_login",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_invite_family_id",
            table: "invite",
            column: "family_id",
            filter: "used_at IS NULL AND cancelled_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_invite_token_hash",
            table: "invite",
            column: "token_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_person_account_id",
            table: "person",
            column: "account_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_person_family_id",
            table: "person",
            column: "family_id",
            unique: true,
            filter: "is_owner");

        migrationBuilder.CreateIndex(
            name: "ix_tombstone_family_id_counter",
            table: "tombstone",
            columns: new[] { "family_id", "counter" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "account_claim");

        migrationBuilder.DropTable(
            name: "account_login");

        migrationBuilder.DropTable(
            name: "account_token");

        migrationBuilder.DropTable(
            name: "invite");

        migrationBuilder.DropTable(
            name: "person");

        migrationBuilder.DropTable(
            name: "tombstone");

        migrationBuilder.DropTable(
            name: "account");

        migrationBuilder.DropTable(
            name: "family");
    }
}
