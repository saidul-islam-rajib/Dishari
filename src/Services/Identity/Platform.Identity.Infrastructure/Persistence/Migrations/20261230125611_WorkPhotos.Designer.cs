using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Identity.Infrastructure.Persistence;


namespace Platform.Identity.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(IdentityContext))]
    [Migration("20261230125611_WorkPhotos")]
    partial class WorkPhotos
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

            modelBuilder.Entity("Platform.Identity.Domain.Licences.CompanyService", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<bool>("IsOn")
                        .HasColumnType("boolean")
                        .HasColumnName("is_on");

                    b.Property<DateOnly>("LastDay")
                        .HasColumnType("date")
                        .HasColumnName("last_day");

                    b.Property<string>("Licence")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("licence");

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
                        .HasName("pk_company_services");

                    b.HasIndex("Service")
                        .IsUnique()
                        .HasDatabaseName("ix_company_services_service");

                    b.ToTable("company_services");
                });

            modelBuilder.Entity("Platform.Identity.Domain.Papers.Paper", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset?>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<Guid?>("DecidedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("decided_by");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<DateTimeOffset>("GivenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("given_at");

                    b.Property<byte[]>("HeldNumber")
                        .HasColumnType("bytea")
                        .HasColumnName("held_number");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<DateOnly?>("LastDay")
                        .HasColumnType("date")
                        .HasColumnName("last_day");

                    b.Property<byte[]>("NumberContent")
                        .HasColumnType("bytea")
                        .HasColumnName("number_content");

                    b.Property<byte[]>("NumberIndex")
                        .HasColumnType("bytea")
                        .HasColumnName("number_index");

                    b.Property<string>("Pictures")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("pictures");

                    b.Property<string>("RefusalNote")
                        .HasColumnType("text")
                        .HasColumnName("refusal_note");

                    b.Property<string>("RefusalReason")
                        .HasColumnType("text")
                        .HasColumnName("refusal_reason");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid?>("VehicleId")
                        .HasColumnType("uuid")
                        .HasColumnName("vehicle_id");

                    b.HasKey("Id")
                        .HasName("pk_papers");

                    b.HasIndex("VehicleId")
                        .HasDatabaseName("ix_papers_vehicle_id");

                    b.HasIndex("AccountId", "Kind")
                        .HasDatabaseName("ix_papers_account_id_kind");

                    b.HasIndex("Kind", "HeldNumber")
                        .IsUnique()
                        .HasDatabaseName("ix_papers_kind_held_number");

                    b.HasIndex("Kind", "NumberIndex")
                        .HasDatabaseName("ix_papers_kind_number_index");

                    b.HasIndex("State", "GivenAt")
                        .HasDatabaseName("ix_papers_state_given_at");

                    b.ToTable("papers");
                });

            modelBuilder.Entity("Platform.Identity.Domain.Papers.PaperPicture", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<byte[]>("Content")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("content");

                    b.Property<string>("Format")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("format");

                    b.Property<bool>("IsForWork")
                        .HasColumnType("boolean")
                        .HasColumnName("is_for_work");

                    b.Property<DateTimeOffset>("KeptAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("kept_at");

                    b.Property<Guid?>("PaperId")
                        .HasColumnType("uuid")
                        .HasColumnName("paper_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_paper_pictures");

                    b.HasIndex("PaperId")
                        .HasDatabaseName("ix_paper_pictures_paper_id");

                    b.HasIndex("AccountId", "KeptAt")
                        .HasDatabaseName("ix_paper_pictures_account_id_kept_at");

                    b.ToTable("paper_pictures");
                });

            modelBuilder.Entity("Platform.Identity.Domain.People.Person", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<bool?>("IsWoman")
                        .HasColumnType("boolean")
                        .HasColumnName("is_woman");

                    b.Property<byte[]>("NameContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("name_content");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Standing")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("standing");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_people");

                    b.ToTable("people");
                });

            modelBuilder.Entity("Platform.Identity.Domain.Riders.RiderProfile", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("City")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("city");

                    b.Property<DateTimeOffset?>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<Guid?>("DecidedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("decided_by");

                    b.Property<string>("InvitedBy")
                        .HasColumnType("text")
                        .HasColumnName("invited_by");

                    b.Property<DateTimeOffset?>("LessonPassedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("lesson_passed_at");

                    b.Property<DateTimeOffset>("OpenedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("opened_at");

                    b.Property<string>("Reason")
                        .HasColumnType("text")
                        .HasColumnName("reason");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset?>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<string>("Standing")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("standing");

                    b.Property<DateTimeOffset?>("StandingAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("standing_at");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid?>("VehicleInUse")
                        .HasColumnType("uuid")
                        .HasColumnName("vehicle_in_use");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_rider_profiles");

                    b.HasIndex("State", "StandingAt")
                        .HasDatabaseName("ix_rider_profiles_state_standing_at");

                    b.ToTable("rider_profiles");
                });

            modelBuilder.Entity("Platform.Identity.Domain.Riders.Vehicle", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset>("AddedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("added_at");

                    b.Property<string>("Brand")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("brand");

                    b.Property<string>("Color")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("color");

                    b.Property<bool>("IsOwn")
                        .HasColumnType("boolean")
                        .HasColumnName("is_own");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<string>("Model")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("model");

                    b.Property<byte[]>("PlateContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("plate_content");

                    b.Property<byte[]>("PlateIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("plate_index");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Year")
                        .HasColumnType("integer")
                        .HasColumnName("year");

                    b.HasKey("Id")
                        .HasName("pk_vehicles");

                    b.HasIndex("AccountId")
                        .HasDatabaseName("ix_vehicles_account_id");

                    b.HasIndex("PlateIndex")
                        .HasDatabaseName("ix_vehicles_plate_index");

                    b.ToTable("vehicles");
                });

            modelBuilder.Entity("Platform.Identity.Domain.Rules.VehicleRule", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<bool>("IsOffered")
                        .HasColumnType("boolean")
                        .HasColumnName("is_offered");

                    b.Property<string>("Papers")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("papers");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Seats")
                        .HasColumnType("integer")
                        .HasColumnName("seats");

                    b.Property<string>("Vehicle")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("vehicle");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_vehicle_rules");

                    b.HasIndex("Vehicle")
                        .IsUnique()
                        .HasDatabaseName("ix_vehicle_rules_vehicle");

                    b.ToTable("vehicle_rules");
                });

            modelBuilder.Entity("Platform.Identity.Domain.WorkPhotos.WorkPhoto", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("AgreedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("agreed_at");

                    b.Property<DateTimeOffset?>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<Guid?>("DecidedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("decided_by");

                    b.Property<DateOnly>("GoodUntil")
                        .HasColumnType("date")
                        .HasColumnName("good_until");

                    b.Property<string>("Note")
                        .HasColumnType("text")
                        .HasColumnName("note");

                    b.Property<string>("OffReason")
                        .HasColumnType("text")
                        .HasColumnName("off_reason");

                    b.Property<Guid?>("PictureId")
                        .HasColumnType("uuid")
                        .HasColumnName("picture_id");

                    b.Property<string>("Refusal")
                        .HasColumnType("text")
                        .HasColumnName("refusal");

                    b.Property<string>("RefusalNote")
                        .HasColumnType("text")
                        .HasColumnName("refusal_note");

                    b.Property<int>("RefusedInARow")
                        .HasColumnType("integer")
                        .HasColumnName("refused_in_a_row");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset?>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.HasKey("Id")
                        .HasName("pk_work_photos");

                    b.HasIndex("State", "SentAt")
                        .HasDatabaseName("ix_work_photos_state_sent_at");

                    b.ToTable("work_photos");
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
