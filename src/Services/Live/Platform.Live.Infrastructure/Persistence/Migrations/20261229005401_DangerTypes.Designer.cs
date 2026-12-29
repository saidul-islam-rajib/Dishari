using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Live.Infrastructure.Persistence;


namespace Platform.Live.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(LiveContext))]
    [Migration("20261229005401_DangerTypes")]
    partial class DangerTypes
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.16")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.Entity("Platform.Access.EndedSession", b =>
                {
                    b.Property<Guid>("SessionId")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("session_id");

                    b.Property<DateTimeOffset>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.HasKey("SessionId")
                        .HasName("pk_ended_sessions");

                    b.HasIndex("EndedAt")
                        .HasDatabaseName("ix_ended_sessions_ended_at");

                    b.ToTable("ended_sessions", (string)null);
                });

            modelBuilder.Entity("Platform.Access.RightsCopy", b =>
                {
                    b.Property<int>("Id")
                        .HasColumnType("integer")
                        .HasColumnName("id");

                    b.Property<string>("Roles")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("roles");

                    b.Property<long>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("bigint")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_known_rights");

                    b.ToTable("known_rights", (string)null);
                });

            modelBuilder.Entity("Platform.Live.Domain.DangerTypes.DangerType", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<int?>("EndsAfterMinutes")
                        .HasColumnType("integer")
                        .HasColumnName("ends_after_minutes");

                    b.Property<string>("Key")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("key");

                    b.Property<bool>("On")
                        .HasColumnType("boolean")
                        .HasColumnName("on");

                    b.Property<int?>("RecheckAfterHours")
                        .HasColumnType("integer")
                        .HasColumnName("recheck_after_hours");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_danger_types");

                    b.HasIndex("Key")
                        .IsUnique()
                        .HasDatabaseName("ix_danger_types_key");

                    b.ToTable("danger_types");
                });

            modelBuilder.Entity("Platform.Settings.KnownSetting", b =>
                {
                    b.Property<string>("Key")
                        .HasColumnType("text")
                        .HasColumnName("key");

                    b.Property<string>("Value")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("value");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Key")
                        .HasName("pk_known_settings");

                    b.ToTable("known_settings", (string)null);
                });
        }
    }
}
