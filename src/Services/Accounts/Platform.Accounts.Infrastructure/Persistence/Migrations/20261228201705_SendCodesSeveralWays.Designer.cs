using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Accounts.Infrastructure.Persistence;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(AccountsContext))]
    [Migration("20261228201705_SendCodesSeveralWays")]
    partial class SendCodesSeveralWays
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.16")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.Entity("Platform.Accounts.Domain.Accounts.Account", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("name");

                    b.Property<byte[]>("NumberContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("number_content");

                    b.Property<byte[]>("NumberIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("number_index");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_accounts");

                    b.HasIndex("NumberIndex")
                        .IsUnique()
                        .HasDatabaseName("ix_accounts_number_index");

                    b.ToTable("accounts");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Codes.CodeRequest", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Channel")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("channel");

                    b.Property<byte[]>("CodeContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("code_content");

                    b.Property<DateTimeOffset>("ExpiresAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("expires_at");

                    b.Property<string>("Language")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("language");

                    b.Property<byte[]>("NumberContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("number_content");

                    b.Property<byte[]>("NumberIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("number_index");

                    b.Property<Guid>("PhoneId")
                        .HasColumnType("uuid")
                        .HasColumnName("phone_id");

                    b.Property<DateTimeOffset>("RequestedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("requested_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<int>("TimesSent")
                        .HasColumnType("integer")
                        .HasColumnName("times_sent");

                    b.Property<int>("TriesLeft")
                        .HasColumnType("integer")
                        .HasColumnName("tries_left");

                    b.Property<DateTimeOffset?>("UsedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("used_at");

                    b.HasKey("Id")
                        .HasName("pk_code_requests");

                    b.HasIndex("NumberIndex", "RequestedAt")
                        .HasDatabaseName("ix_code_requests_number_index_requested_at");

                    b.HasIndex("PhoneId", "RequestedAt")
                        .HasDatabaseName("ix_code_requests_phone_id_requested_at");

                    b.ToTable("code_requests");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Phones.Phone", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("AppVersion")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("app_version");

                    b.Property<DateTimeOffset>("FirstSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("first_seen_at");

                    b.Property<Guid>("InstallId")
                        .HasColumnType("uuid")
                        .HasColumnName("install_id");

                    b.Property<DateTimeOffset>("LastSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_seen_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<byte[]>("SecretHash")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("secret_hash");

                    b.Property<string>("System")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("system");

                    b.HasKey("Id")
                        .HasName("pk_phones");

                    b.HasIndex("InstallId")
                        .IsUnique()
                        .HasDatabaseName("ix_phones_install_id");

                    b.ToTable("phones");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Settings.Setting", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Audience")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("audience");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<string>("DefaultValue")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("default_value");

                    b.Property<string>("Key")
                        .IsRequired()
                        .HasMaxLength(120)
                        .HasColumnType("character varying(120)")
                        .HasColumnName("key");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Rules")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("rules");

                    b.Property<string>("Service")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("service");

                    b.Property<string>("Texts")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("texts");

                    b.Property<string>("Value")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("value");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_settings");

                    b.HasIndex("Key")
                        .IsUnique()
                        .HasDatabaseName("ix_settings_key");

                    b.ToTable("settings");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Settings.SettingChange", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<Guid?>("ChangedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("changed_by");

                    b.Property<string>("Reason")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("reason");

                    b.Property<Guid>("SettingId")
                        .HasColumnType("uuid")
                        .HasColumnName("setting_id");

                    b.Property<int?>("Undoes")
                        .HasColumnType("integer")
                        .HasColumnName("undoes");

                    b.Property<string>("Value")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("value");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_setting_changes");

                    b.HasIndex("SettingId", "Version")
                        .IsUnique()
                        .HasDatabaseName("ix_setting_changes_setting_id_version");

                    b.ToTable("setting_changes");
                });

            modelBuilder.Entity("Platform.Application.AuditRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Action")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("action");

                    b.Property<DateTimeOffset>("At")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("at");

                    b.Property<Guid>("By")
                        .HasColumnType("uuid")
                        .HasColumnName("by");

                    b.PrimitiveCollection<string[]>("Failures")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("failures");

                    b.Property<string>("Reason")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("reason");

                    b.Property<string>("Target")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("target");

                    b.HasKey("Id")
                        .HasName("pk_audit_records");

                    b.HasIndex("By", "Id")
                        .HasDatabaseName("ix_audit_records_by_id");

                    b.HasIndex("Target", "Id")
                        .HasDatabaseName("ix_audit_records_target_id");

                    b.ToTable("audit_records");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Codes.CodeRequest", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Phones.Phone", null)
                        .WithMany()
                        .HasForeignKey("PhoneId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_code_requests_phones_phone_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Settings.SettingChange", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Settings.Setting", null)
                        .WithMany()
                        .HasForeignKey("SettingId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_setting_changes_settings_setting_id");
                });
        }
    }
}
