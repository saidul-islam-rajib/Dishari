using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Live.Infrastructure.Persistence;


namespace Platform.Live.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(LiveContext))]
    [Migration("20261230123934_RideSpeeds")]
    partial class RideSpeeds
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

            modelBuilder.Entity("Platform.Live.Domain.Conditions.Condition", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("EndsAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ends_at");

                    b.Property<string>("Key")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("key");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_conditions");

                    b.HasIndex("Key")
                        .IsUnique()
                        .HasDatabaseName("ix_conditions_key");

                    b.ToTable("conditions");
                });

            modelBuilder.Entity("Platform.Live.Domain.Corrections.PlaceCorrection", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid?>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset?>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<Guid?>("DecidedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("decided_by");

                    b.Property<double>("Latitude")
                        .HasColumnType("double precision")
                        .HasColumnName("latitude");

                    b.Property<double>("Longitude")
                        .HasColumnType("double precision")
                        .HasColumnName("longitude");

                    b.Property<string>("Name")
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<string>("Note")
                        .HasColumnType("text")
                        .HasColumnName("note");

                    b.Property<bool>("OtherSide")
                        .HasColumnType("boolean")
                        .HasColumnName("other_side");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid?>("SubjectId")
                        .HasColumnType("uuid")
                        .HasColumnName("subject_id");

                    b.Property<string>("Thing")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("thing");

                    b.HasKey("Id")
                        .HasName("pk_place_corrections");

                    b.HasIndex("AccountId", "SentAt")
                        .HasDatabaseName("ix_place_corrections_account_id_sent_at");

                    b.HasIndex("State", "SentAt")
                        .HasDatabaseName("ix_place_corrections_state_sent_at");

                    b.ToTable("place_corrections");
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

            modelBuilder.Entity("Platform.Live.Domain.Dangers.Danger", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("AddedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("added_at");

                    b.Property<Guid?>("AddedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("added_by");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<DateTimeOffset>("ConfirmedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("confirmed_at");

                    b.Property<DateTimeOffset?>("EndsAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ends_at");

                    b.Property<string>("Facts")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("facts");

                    b.Property<bool>("Filled")
                        .HasColumnType("boolean")
                        .HasColumnName("filled");

                    b.Property<double>("Latitude")
                        .HasColumnType("double precision")
                        .HasColumnName("latitude");

                    b.Property<double>("Longitude")
                        .HasColumnType("double precision")
                        .HasColumnName("longitude");

                    b.Property<long>("Order")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("bigint")
                        .HasColumnName("order");

                    NpgsqlPropertyBuilderExtensions.UseIdentityAlwaysColumn(b.Property<long>("Order"));

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<string>("Type")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("type");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_dangers");

                    b.HasIndex("Latitude", "Longitude")
                        .HasDatabaseName("ix_dangers_latitude_longitude");

                    b.HasIndex("State", "Order")
                        .HasDatabaseName("ix_dangers_state_order");

                    b.HasIndex("Type", "ConfirmedAt")
                        .HasDatabaseName("ix_dangers_type_confirmed_at");

                    b.ToTable("dangers");
                });

            modelBuilder.Entity("Platform.Live.Domain.Dangers.DangerChange", b =>
                {
                    b.Property<Guid>("DangerId")
                        .HasColumnType("uuid")
                        .HasColumnName("danger_id");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<Guid?>("ChangedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("changed_by");

                    b.Property<string>("Facts")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("facts");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<Guid>("Operation")
                        .HasColumnType("uuid")
                        .HasColumnName("operation");

                    b.Property<string>("Reason")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("reason");

                    b.HasKey("DangerId", "Version")
                        .HasName("pk_danger_changes");

                    b.HasIndex("Operation")
                        .HasDatabaseName("ix_danger_changes_operation");

                    b.ToTable("danger_changes");
                });

            modelBuilder.Entity("Platform.Live.Domain.Dangers.DangerDoubt", b =>
                {
                    b.Property<Guid>("DangerId")
                        .HasColumnType("uuid")
                        .HasColumnName("danger_id");

                    b.Property<Guid>("DoubtId")
                        .HasColumnType("uuid")
                        .HasColumnName("doubt_id");

                    b.Property<DateTimeOffset>("WarnedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("warned_at");

                    b.HasKey("DangerId", "DoubtId")
                        .HasName("pk_danger_doubts");

                    b.ToTable("danger_doubts");
                });

            modelBuilder.Entity("Platform.Live.Domain.Dangers.JudgedHole", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<int>("Number")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.HasKey("Id")
                        .HasName("pk_judged_holes");

                    b.ToTable("judged_holes");
                });

            modelBuilder.Entity("Platform.Live.Domain.Rides.RideReport", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("AppVersion")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)")
                        .HasColumnName("app_version");

                    b.Property<int?>("BatteryUsed")
                        .HasColumnType("integer")
                        .HasColumnName("battery_used");

                    b.Property<int>("Beeps")
                        .HasColumnType("integer")
                        .HasColumnName("beeps");

                    b.Property<DateOnly>("Day")
                        .HasColumnType("date")
                        .HasColumnName("day");

                    b.Property<bool>("Failed")
                        .HasColumnType("boolean")
                        .HasColumnName("failed");

                    b.Property<int>("Failures")
                        .HasColumnType("integer")
                        .HasColumnName("failures");

                    b.Property<int>("Late")
                        .HasColumnType("integer")
                        .HasColumnName("late");

                    b.Property<int>("Minutes")
                        .HasColumnType("integer")
                        .HasColumnName("minutes");

                    b.Property<int>("NoMapSeconds")
                        .HasColumnType("integer")
                        .HasColumnName("no_map_seconds");

                    b.Property<int>("PausedSeconds")
                        .HasColumnType("integer")
                        .HasColumnName("paused_seconds");

                    b.Property<string>("Phone")
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("phone");

                    b.Property<int>("Repeats")
                        .HasColumnType("integer")
                        .HasColumnName("repeats");

                    b.Property<int>("Restarts")
                        .HasColumnType("integer")
                        .HasColumnName("restarts");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Seat")
                        .HasColumnType("text")
                        .HasColumnName("seat");

                    b.Property<string>("System")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)")
                        .HasColumnName("system");

                    b.Property<string>("Vehicle")
                        .HasColumnType("text")
                        .HasColumnName("vehicle");

                    b.Property<int>("Warnings")
                        .HasColumnType("integer")
                        .HasColumnName("warnings");

                    b.ComplexProperty(typeof(Dictionary<string, object>), "Silent", "Platform.Live.Domain.Rides.RideReport.Silent#SpeedSums", b1 =>
                        {
                            b1.IsRequired();

                            b1.Property<double>("Drop")
                                .HasColumnType("double precision")
                                .HasColumnName("silent_drop");

                            b1.Property<double>("DropSquares")
                                .HasColumnType("double precision")
                                .HasColumnName("silent_drop_squares");

                            b1.Property<int>("Passes")
                                .HasColumnType("integer")
                                .HasColumnName("silent_passes");

                            b1.Property<double>("Speed")
                                .HasColumnType("double precision")
                                .HasColumnName("silent_speed");
                        });

                    b.ComplexProperty(typeof(Dictionary<string, object>), "Warned", "Platform.Live.Domain.Rides.RideReport.Warned#SpeedSums", b1 =>
                        {
                            b1.IsRequired();

                            b1.Property<double>("Drop")
                                .HasColumnType("double precision")
                                .HasColumnName("warned_drop");

                            b1.Property<double>("DropSquares")
                                .HasColumnType("double precision")
                                .HasColumnName("warned_drop_squares");

                            b1.Property<int>("Passes")
                                .HasColumnType("integer")
                                .HasColumnName("warned_passes");

                            b1.Property<double>("Speed")
                                .HasColumnType("double precision")
                                .HasColumnName("warned_speed");
                        });

                    b.ComplexProperty(typeof(Dictionary<string, object>), "WarnedLate", "Platform.Live.Domain.Rides.RideReport.WarnedLate#SpeedSums", b1 =>
                        {
                            b1.IsRequired();

                            b1.Property<double>("Drop")
                                .HasColumnType("double precision")
                                .HasColumnName("late_drop");

                            b1.Property<double>("DropSquares")
                                .HasColumnType("double precision")
                                .HasColumnName("late_drop_squares");

                            b1.Property<int>("Passes")
                                .HasColumnType("integer")
                                .HasColumnName("late_passes");

                            b1.Property<double>("Speed")
                                .HasColumnType("double precision")
                                .HasColumnName("late_speed");
                        });

                    b.HasKey("Id")
                        .HasName("pk_ride_reports");

                    b.HasIndex("Day")
                        .HasDatabaseName("ix_ride_reports_day");

                    b.ToTable("ride_reports");
                });

            modelBuilder.Entity("Platform.Live.Domain.RoadLetters.RoadLetter", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.PrimitiveCollection<Guid[]>("Holes")
                        .IsRequired()
                        .HasColumnType("uuid[]")
                        .HasColumnName("holes");

                    b.Property<string>("Office")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("office");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<Guid>("SentBy")
                        .HasColumnType("uuid")
                        .HasColumnName("sent_by");

                    b.HasKey("Id")
                        .HasName("pk_road_letters");

                    b.ToTable("road_letters");
                });

            modelBuilder.Entity("Platform.Live.Domain.Roads.Landmark", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<double>("Latitude")
                        .HasColumnType("double precision")
                        .HasColumnName("latitude");

                    b.Property<double>("Longitude")
                        .HasColumnType("double precision")
                        .HasColumnName("longitude");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_landmarks");

                    b.ToTable("landmarks");
                });

            modelBuilder.Entity("Platform.Live.Domain.Roads.RoadLine", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Height")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("height");

                    b.Property<string>("Lanes")
                        .HasColumnType("jsonb")
                        .HasColumnName("lanes");

                    b.Property<DateTimeOffset>("LearnedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("learned_at");

                    b.Property<string>("Name")
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<string>("Points")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("points");

                    b.Property<int>("Rides")
                        .HasColumnType("integer")
                        .HasColumnName("rides");

                    b.Property<string>("Road")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("road");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_road_lines");

                    b.ToTable("road_lines");
                });

            modelBuilder.Entity("Platform.Live.Domain.Roads.RoadRide", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("AddedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("added_at");

                    b.Property<Guid>("AddedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("added_by");

                    b.Property<int>("BetterLines")
                        .HasColumnType("integer")
                        .HasColumnName("better_lines");

                    b.Property<int>("NewLines")
                        .HasColumnType("integer")
                        .HasColumnName("new_lines");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.ComplexProperty(typeof(Dictionary<string, object>), "Lane", "Platform.Live.Domain.Roads.RoadRide.Lane#LaneScore", b1 =>
                        {
                            b1.IsRequired();

                            b1.Property<int>("SureRight")
                                .HasColumnType("integer")
                                .HasColumnName("sure_right");

                            b1.Property<int>("SureWrong")
                                .HasColumnType("integer")
                                .HasColumnName("sure_wrong");

                            b1.Property<int>("UnsureRight")
                                .HasColumnType("integer")
                                .HasColumnName("unsure_right");

                            b1.Property<int>("UnsureWrong")
                                .HasColumnType("integer")
                                .HasColumnName("unsure_wrong");
                        });

                    b.HasKey("Id")
                        .HasName("pk_road_rides");

                    b.ToTable("road_rides");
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

            modelBuilder.Entity("Platform.Live.Domain.Dangers.DangerChange", b =>
                {
                    b.HasOne("Platform.Live.Domain.Dangers.Danger", null)
                        .WithMany()
                        .HasForeignKey("DangerId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_danger_changes_dangers_danger_id");
                });

            modelBuilder.Entity("Platform.Live.Domain.Dangers.DangerDoubt", b =>
                {
                    b.HasOne("Platform.Live.Domain.Dangers.Danger", null)
                        .WithMany()
                        .HasForeignKey("DangerId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_danger_doubts_dangers_danger_id");
                });
        }
    }
}
