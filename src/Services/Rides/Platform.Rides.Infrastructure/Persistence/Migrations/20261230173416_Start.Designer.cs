using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Rides.Infrastructure.Persistence;


namespace Platform.Rides.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(RidesContext))]
    [Migration("20261230173416_Start")]
    partial class Start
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

            modelBuilder.Entity("Platform.Rides.Domain.Areas.KnownLicence", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateOnly?>("GoodUntil")
                        .HasColumnType("date")
                        .HasColumnName("good_until");

                    b.Property<bool>("IsOpen")
                        .HasColumnType("boolean")
                        .HasColumnName("is_open");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Service")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("service");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_known_licences");

                    b.HasIndex("Service")
                        .IsUnique()
                        .HasDatabaseName("ix_known_licences_service");

                    b.ToTable("known_licences");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Areas.RideArea", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Corners")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("corners");

                    b.Property<string>("Hours")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("hours");

                    b.Property<string>("Kinds")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("kinds");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<string>("Pause")
                        .HasColumnType("jsonb")
                        .HasColumnName("pause");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_ride_areas");

                    b.ToTable("ride_areas");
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
