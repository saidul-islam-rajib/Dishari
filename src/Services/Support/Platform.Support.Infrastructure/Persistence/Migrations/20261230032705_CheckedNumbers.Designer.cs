using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Support.Infrastructure.Persistence;


namespace Platform.Support.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(SupportContext))]
    [Migration("20261230032705_CheckedNumbers")]
    partial class CheckedNumbers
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

            modelBuilder.Entity("Platform.Support.Domain.Numbers.CheckedNumber", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("CheckedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("checked_at");

                    b.Property<Guid?>("CheckedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("checked_by");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<string>("Number")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("number");

                    b.Property<string>("Office")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("office");

                    b.Property<int>("Place")
                        .HasColumnType("integer")
                        .HasColumnName("place");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Source")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("source");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.ComplexProperty(typeof(Dictionary<string, object>), "Hours", "Platform.Support.Domain.Numbers.CheckedNumber.Hours#OpenHours", b1 =>
                        {
                            b1.Property<TimeOnly>("From")
                                .HasColumnType("time without time zone")
                                .HasColumnName("from");

                            b1.Property<TimeOnly>("To")
                                .HasColumnType("time without time zone")
                                .HasColumnName("to");
                        });

                    b.HasKey("Id")
                        .HasName("pk_checked_numbers");

                    b.HasIndex("Kind", "Number")
                        .IsUnique()
                        .HasDatabaseName("ix_checked_numbers_kind_number");

                    b.ToTable("checked_numbers");
                });
        }
    }
}
