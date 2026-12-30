using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Evidence.Infrastructure.Persistence;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(EvidenceContext))]
    [Migration("20261230130212_PictureGuide")]
    partial class PictureGuide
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

            modelBuilder.Entity("Platform.Evidence.Domain.Misuse.MisuseStep", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset?>("AskedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("asked_at");

                    b.Property<DateTimeOffset?>("EndsAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ends_at");

                    b.Property<DateTimeOffset>("GivenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("given_at");

                    b.Property<Guid>("GivenBy")
                        .HasColumnType("uuid")
                        .HasColumnName("given_by");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<string>("LiftReason")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("lift_reason");

                    b.Property<DateTimeOffset?>("LiftedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("lifted_at");

                    b.Property<Guid?>("LiftedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("lifted_by");

                    b.Property<string>("Question")
                        .HasMaxLength(1000)
                        .HasColumnType("character varying(1000)")
                        .HasColumnName("question");

                    b.Property<string>("Reason")
                        .IsRequired()
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("reason");

                    b.Property<DateTimeOffset?>("RepliedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("replied_at");

                    b.Property<Guid?>("RepliedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("replied_by");

                    b.Property<string>("Reply")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("reply");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Scope")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("scope");

                    b.HasKey("Id")
                        .HasName("pk_misuse_steps");

                    b.HasIndex("AskedAt")
                        .HasDatabaseName("ix_misuse_steps_asked_at")
                        .HasFilter("replied_at IS NULL AND lifted_at IS NULL");

                    b.HasIndex("AccountId", "GivenAt")
                        .HasDatabaseName("ix_misuse_steps_account_id_given_at");

                    b.ToTable("misuse_steps");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Models.LiveChange", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("At")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("at");

                    b.Property<Guid>("By")
                        .HasColumnType("uuid")
                        .HasColumnName("by");

                    b.Property<int?>("Number")
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.Property<int>("Order")
                        .HasColumnType("integer")
                        .HasColumnName("order");

                    b.Property<string>("Step")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("step");

                    b.HasKey("Id")
                        .HasName("pk_live_changes");

                    b.HasIndex("Order")
                        .IsUnique()
                        .HasDatabaseName("ix_live_changes_order");

                    b.ToTable("live_changes");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Models.PotholeModel", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("BroughtAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("brought_at");

                    b.Property<Guid>("BroughtBy")
                        .HasColumnType("uuid")
                        .HasColumnName("brought_by");

                    b.Property<string>("Facts")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("facts");

                    b.Property<string>("Fingerprint")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("fingerprint");

                    b.Property<int>("Number")
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_pothole_models");

                    b.HasIndex("Fingerprint")
                        .IsUnique()
                        .HasDatabaseName("ix_pothole_models_fingerprint");

                    b.HasIndex("Number")
                        .IsUnique()
                        .HasDatabaseName("ix_pothole_models_number");

                    b.ToTable("pothole_models");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Moves.SuddenMove", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("Hour")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("hour");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<Guid>("PlaceId")
                        .HasColumnType("uuid")
                        .HasColumnName("place_id");

                    b.Property<Guid>("RiderId")
                        .HasColumnType("uuid")
                        .HasColumnName("rider_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.HasKey("Id")
                        .HasName("pk_sudden_moves");

                    b.HasIndex("PlaceId")
                        .HasDatabaseName("ix_sudden_moves_place_id");

                    b.HasIndex("SentAt")
                        .HasDatabaseName("ix_sudden_moves_sent_at");

                    b.HasIndex("RiderId", "SentAt")
                        .HasDatabaseName("ix_sudden_moves_rider_id_sent_at");

                    b.ToTable("sudden_moves");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Moves.SuddenPlace", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<int>("Brakes")
                        .HasColumnType("integer")
                        .HasColumnName("brakes");

                    b.Property<DateTimeOffset?>("ClosedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("closed_at");

                    b.Property<int?>("Direction")
                        .HasColumnType("integer")
                        .HasColumnName("direction");

                    b.Property<DateTimeOffset>("LastHour")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_hour");

                    b.Property<DateTimeOffset>("LastSentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_sent_at");

                    b.Property<double>("Latitude")
                        .HasColumnType("double precision")
                        .HasColumnName("latitude");

                    b.Property<double>("Longitude")
                        .HasColumnType("double precision")
                        .HasColumnName("longitude");

                    b.Property<int>("Riders")
                        .HasColumnType("integer")
                        .HasColumnName("riders");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<int>("Swerves")
                        .HasColumnType("integer")
                        .HasColumnName("swerves");

                    b.HasKey("Id")
                        .HasName("pk_sudden_places");

                    b.HasIndex("Latitude", "Longitude")
                        .HasDatabaseName("ix_sudden_places_latitude_longitude");

                    b.HasIndex("State", "Id")
                        .HasDatabaseName("ix_sudden_places_state_id");

                    b.ToTable("sudden_places");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Reports.Report", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Answer")
                        .HasColumnType("text")
                        .HasColumnName("answer");

                    b.Property<int>("Decisions")
                        .HasColumnType("integer")
                        .HasColumnName("decisions");

                    b.Property<DateTimeOffset?>("DoubtedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("doubted_at");

                    b.PrimitiveCollection<Guid[]>("Files")
                        .IsRequired()
                        .HasColumnType("uuid[]")
                        .HasColumnName("files");

                    b.Property<DateTimeOffset?>("HeldUntil")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("held_until");

                    b.Property<Guid?>("HolderId")
                        .HasColumnType("uuid")
                        .HasColumnName("holder_id");

                    b.Property<string>("Hole")
                        .HasColumnType("jsonb")
                        .HasColumnName("hole");

                    b.Property<int>("Joined")
                        .HasColumnType("integer")
                        .HasColumnName("joined");

                    b.Property<Guid?>("LeadId")
                        .HasColumnType("uuid")
                        .HasColumnName("lead_id");

                    b.Property<bool>("NeedsSecondLook")
                        .HasColumnType("boolean")
                        .HasColumnName("needs_second_look");

                    b.Property<Guid?>("ReporterId")
                        .HasColumnType("uuid")
                        .HasColumnName("reporter_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset?>("SeenAgainAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("seen_again_at");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.PrimitiveCollection<string[]>("Signs")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("signs");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<int>("UnsureReviewers")
                        .HasColumnType("integer")
                        .HasColumnName("unsure_reviewers");

                    b.ComplexProperty(typeof(Dictionary<string, object>), "Find", "Platform.Evidence.Domain.Reports.Report.Find#ModelFind", b1 =>
                        {
                            b1.Property<bool>("Alone")
                                .HasColumnType("boolean")
                                .HasColumnName("alone");

                            b1.Property<double>("Certainty")
                                .HasColumnType("double precision")
                                .HasColumnName("certainty");

                            b1.Property<double>("Chance")
                                .HasColumnType("double precision")
                                .HasColumnName("chance");

                            b1.Property<int>("Model")
                                .HasColumnType("integer")
                                .HasColumnName("model");

                            b1.Property<double>("WidthMetres")
                                .HasColumnType("double precision")
                                .HasColumnName("width_metres");
                        });

                    b.ComplexProperty(typeof(Dictionary<string, object>), "Sighting", "Platform.Evidence.Domain.Reports.Report.Sighting#Sighting", b1 =>
                        {
                            b1.IsRequired();

                            b1.Property<double?>("AccuracyMetres")
                                .HasColumnType("double precision")
                                .HasColumnName("accuracy_metres");

                            b1.Property<int?>("Direction")
                                .HasColumnType("integer")
                                .HasColumnName("direction");

                            b1.Property<string>("Height")
                                .IsRequired()
                                .HasColumnType("text")
                                .HasColumnName("height");

                            b1.Property<double>("Latitude")
                                .HasColumnType("double precision")
                                .HasColumnName("latitude");

                            b1.Property<double>("Longitude")
                                .HasColumnType("double precision")
                                .HasColumnName("longitude");

                            b1.Property<string>("Note")
                                .HasColumnType("text")
                                .HasColumnName("note");

                            b1.Property<double?>("PhoneMetres")
                                .HasColumnType("double precision")
                                .HasColumnName("phone_metres");

                            b1.Property<bool>("Pretended")
                                .HasColumnType("boolean")
                                .HasColumnName("pretended");

                            b1.Property<DateTimeOffset>("SeenAt")
                                .HasColumnType("timestamp with time zone")
                                .HasColumnName("seen_at");

                            b1.Property<string>("Type")
                                .IsRequired()
                                .HasColumnType("text")
                                .HasColumnName("type");
                        });

                    b.ComplexProperty(typeof(Dictionary<string, object>), "Spot", "Platform.Evidence.Domain.Reports.Report.Spot#Place", b1 =>
                        {
                            b1.IsRequired();

                            b1.Property<double>("Latitude")
                                .HasColumnType("double precision")
                                .HasColumnName("spot_latitude");

                            b1.Property<double>("Longitude")
                                .HasColumnType("double precision")
                                .HasColumnName("spot_longitude");
                        });

                    b.HasKey("Id")
                        .HasName("pk_reports");

                    b.HasIndex("DoubtedAt")
                        .HasDatabaseName("ix_reports_doubted_at")
                        .HasFilter("doubted_at IS NOT NULL");

                    b.HasIndex("Files")
                        .HasDatabaseName("ix_reports_files");

                    NpgsqlIndexBuilderExtensions.HasMethod(b.HasIndex("Files"), "gin");

                    b.HasIndex("LeadId")
                        .HasDatabaseName("ix_reports_lead_id");

                    b.HasIndex("SentAt")
                        .HasDatabaseName("ix_reports_sent_at")
                        .HasFilter("lead_id IS NULL AND (state = 'Waiting' OR needs_second_look)");

                    b.HasIndex("ReporterId", "SentAt")
                        .HasDatabaseName("ix_reports_reporter_id_sent_at");

                    b.ToTable("reports");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Reports.ReviewDecision", b =>
                {
                    b.Property<Guid>("ReportId")
                        .HasColumnType("uuid")
                        .HasColumnName("report_id");

                    b.Property<int>("Number")
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.Property<DateTimeOffset>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<string>("Hole")
                        .HasColumnType("jsonb")
                        .HasColumnName("hole");

                    b.Property<bool>("IsSecondLook")
                        .HasColumnType("boolean")
                        .HasColumnName("is_second_look");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<string>("Reason")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("reason");

                    b.Property<Guid?>("ReviewerId")
                        .HasColumnType("uuid")
                        .HasColumnName("reviewer_id");

                    b.Property<DateTimeOffset?>("UndoneAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("undone_at");

                    b.Property<Guid?>("UndoneBy")
                        .HasColumnType("uuid")
                        .HasColumnName("undone_by");

                    b.HasKey("ReportId", "Number")
                        .HasName("pk_review_decisions");

                    b.ToTable("review_decisions");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Rides.Ride", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Bumps")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("bumps");

                    b.Property<Guid>("CollectorId")
                        .HasColumnType("uuid")
                        .HasColumnName("collector_id");

                    b.Property<DateTimeOffset>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<string>("Finds")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("finds");

                    b.Property<string>("Lessons")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("lessons");

                    b.PrimitiveCollection<Guid[]>("LookedVideos")
                        .IsRequired()
                        .HasColumnType("uuid[]")
                        .HasColumnName("looked_videos");

                    b.Property<string>("Parts")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("parts");

                    b.Property<string>("Points")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("points");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<DateTimeOffset>("StartedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("started_at");

                    b.PrimitiveCollection<Guid[]>("VideoIds")
                        .IsRequired()
                        .HasColumnType("uuid[]")
                        .HasColumnName("video_ids");

                    b.HasKey("Id")
                        .HasName("pk_rides");

                    b.HasIndex("VideoIds")
                        .HasDatabaseName("ix_rides_video_ids");

                    NpgsqlIndexBuilderExtensions.HasMethod(b.HasIndex("VideoIds"), "gin");

                    b.HasIndex("CollectorId", "SentAt")
                        .HasDatabaseName("ix_rides_collector_id_sent_at");

                    b.ToTable("rides");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Senders.Sender", b =>
                {
                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset?>("AdultAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("adult_at");

                    b.Property<bool>("HasGuardian")
                        .HasColumnType("boolean")
                        .HasColumnName("has_guardian");

                    b.Property<bool>("LacksNumber")
                        .HasColumnType("boolean")
                        .HasColumnName("lacks_number");

                    b.Property<DateTimeOffset?>("LeftAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("left_at");

                    b.Property<bool>("Trusted")
                        .HasColumnType("boolean")
                        .HasColumnName("trusted");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("AccountId")
                        .HasName("pk_senders");

                    b.ToTable("senders");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Training.GuidePicture", b =>
                {
                    b.Property<string>("Kind")
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("kind");

                    b.Property<Guid>("PictureId")
                        .HasColumnType("uuid")
                        .HasColumnName("picture_id");

                    b.Property<DateTimeOffset>("AddedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("added_at");

                    b.HasKey("Kind", "PictureId")
                        .HasName("pk_guide_pictures");

                    b.HasIndex("PictureId")
                        .HasDatabaseName("ix_guide_pictures_picture_id");

                    b.ToTable("guide_pictures");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Training.RoadSquare", b =>
                {
                    b.Property<string>("Key")
                        .HasColumnType("text")
                        .HasColumnName("key");

                    b.Property<string>("Side")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("side");

                    b.HasKey("Key")
                        .HasName("pk_road_squares");

                    b.ToTable("road_squares");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Training.SetPicture", b =>
                {
                    b.Property<Guid>("SetId")
                        .HasColumnType("uuid")
                        .HasColumnName("set_id");

                    b.Property<Guid>("PictureId")
                        .HasColumnType("uuid")
                        .HasColumnName("picture_id");

                    b.Property<string>("Marking")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("marking");

                    b.Property<Guid>("SenderId")
                        .HasColumnType("uuid")
                        .HasColumnName("sender_id");

                    b.Property<string>("Side")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("side");

                    b.HasKey("SetId", "PictureId")
                        .HasName("pk_set_pictures");

                    b.HasIndex("SenderId")
                        .HasDatabaseName("ix_set_pictures_sender_id");

                    b.ToTable("set_pictures");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Training.TrainingPicture", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("AddedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("added_at");

                    b.Property<DateTimeOffset?>("HeldUntil")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("held_until");

                    b.Property<Guid?>("HolderId")
                        .HasColumnType("uuid")
                        .HasColumnName("holder_id");

                    b.Property<double>("Latitude")
                        .HasColumnType("double precision")
                        .HasColumnName("latitude");

                    b.Property<double>("Longitude")
                        .HasColumnType("double precision")
                        .HasColumnName("longitude");

                    b.Property<DateTimeOffset?>("MarkedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("marked_at");

                    b.Property<Guid?>("MarkerId")
                        .HasColumnType("uuid")
                        .HasColumnName("marker_id");

                    b.Property<string>("Marking")
                        .HasColumnType("jsonb")
                        .HasColumnName("marking");

                    b.Property<string>("Origin")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("origin");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<Guid?>("SecondMarkerId")
                        .HasColumnType("uuid")
                        .HasColumnName("second_marker_id");

                    b.Property<string>("SecondMarking")
                        .HasColumnType("jsonb")
                        .HasColumnName("second_marking");

                    b.Property<Guid>("SenderId")
                        .HasColumnType("uuid")
                        .HasColumnName("sender_id");

                    b.Property<Guid?>("SettledBy")
                        .HasColumnType("uuid")
                        .HasColumnName("settled_by");

                    b.Property<string>("Side")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("side");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<DateTimeOffset>("TakenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("taken_at");

                    b.HasKey("Id")
                        .HasName("pk_training_pictures");

                    b.HasIndex("SenderId")
                        .HasDatabaseName("ix_training_pictures_sender_id");

                    b.HasIndex("State", "AddedAt")
                        .HasDatabaseName("ix_training_pictures_state_added_at");

                    b.ToTable("training_pictures");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Training.TrainingSet", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Counts")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("counts");

                    b.Property<string>("Fingerprint")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("fingerprint");

                    b.Property<DateTimeOffset>("MadeAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("made_at");

                    b.Property<Guid>("MadeBy")
                        .HasColumnType("uuid")
                        .HasColumnName("made_by");

                    b.Property<string>("Names")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("names");

                    b.Property<int>("Number")
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_training_sets");

                    b.HasIndex("Fingerprint")
                        .IsUnique()
                        .HasDatabaseName("ix_training_sets_fingerprint");

                    b.HasIndex("Number")
                        .IsUnique()
                        .HasDatabaseName("ix_training_sets_number");

                    b.ToTable("training_sets");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Uploads.KnownHole", b =>
                {
                    b.Property<Guid>("HoleId")
                        .HasColumnType("uuid")
                        .HasColumnName("hole_id");

                    b.Property<bool>("Gone")
                        .HasColumnType("boolean")
                        .HasColumnName("gone");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("HoleId")
                        .HasName("pk_known_holes");

                    b.ToTable("known_holes");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Uploads.Upload", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("CheckedBy")
                        .HasColumnType("text")
                        .HasColumnName("checked_by");

                    b.Property<long>("CheckedBytes")
                        .HasColumnType("bigint")
                        .HasColumnName("checked_bytes");

                    b.Property<string>("CheckedType")
                        .HasColumnType("text")
                        .HasColumnName("checked_type");

                    b.Property<DateTimeOffset?>("DeletedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("deleted_at");

                    b.Property<DateTimeOffset?>("FirstCopyGoneAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("first_copy_gone_at");

                    b.Property<DateTimeOffset?>("HiddenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("hidden_at");

                    b.Property<long>("KeptBytes")
                        .HasColumnType("bigint")
                        .HasColumnName("kept_bytes");

                    b.Property<DateTimeOffset?>("KeptSince")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("kept_since");

                    b.Property<double?>("LockScore")
                        .HasColumnType("double precision")
                        .HasColumnName("lock_score");

                    b.Property<DateTimeOffset?>("LockedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("locked_at");

                    b.Property<Guid?>("OwnerId")
                        .HasColumnType("uuid")
                        .HasColumnName("owner_id");

                    b.Property<Guid?>("ProvesHoleId")
                        .HasColumnType("uuid")
                        .HasColumnName("proves_hole_id");

                    b.Property<DateTimeOffset?>("PutAwayAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("put_away_at");

                    b.Property<DateTimeOffset?>("ReceivedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("received_at");

                    b.Property<string>("Refusal")
                        .HasColumnType("text")
                        .HasColumnName("refusal");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("StartedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("started_at");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<string>("StorageName")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("storage_name");

                    b.Property<bool>("Teaches")
                        .HasColumnType("boolean")
                        .HasColumnName("teaches");

                    b.Property<Guid?>("VideoId")
                        .HasColumnType("uuid")
                        .HasColumnName("video_id");

                    b.ComplexProperty(typeof(Dictionary<string, object>), "Plan", "Platform.Evidence.Domain.Uploads.Upload.Plan#UploadPlan", b1 =>
                        {
                            b1.IsRequired();

                            b1.Property<long>("Bytes")
                                .HasColumnType("bigint")
                                .HasColumnName("bytes");

                            b1.Property<string>("ContentType")
                                .IsRequired()
                                .HasColumnType("text")
                                .HasColumnName("content_type");

                            b1.Property<string>("Fingerprint")
                                .IsRequired()
                                .HasMaxLength(64)
                                .HasColumnType("character varying(64)")
                                .HasColumnName("fingerprint");

                            b1.Property<string>("Kind")
                                .IsRequired()
                                .HasColumnType("text")
                                .HasColumnName("kind");

                            b1.Property<int>("PartBytes")
                                .HasColumnType("integer")
                                .HasColumnName("part_bytes");
                        });

                    b.HasKey("Id")
                        .HasName("pk_uploads");

                    b.HasIndex("ProvesHoleId")
                        .HasDatabaseName("ix_uploads_proves_hole_id");

                    b.HasIndex("State")
                        .HasDatabaseName("ix_uploads_state")
                        .HasFilter("state <> 'Deleted'");

                    b.HasIndex("OwnerId", "StartedAt")
                        .HasDatabaseName("ix_uploads_owner_id_started_at");

                    b.ToTable("uploads");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Uploads.UploadPart", b =>
                {
                    b.Property<Guid>("UploadId")
                        .HasColumnType("uuid")
                        .HasColumnName("upload_id");

                    b.Property<int>("Number")
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.Property<string>("Fingerprint")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("fingerprint");

                    b.Property<string>("Mark")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("mark");

                    b.HasKey("UploadId", "Number")
                        .HasName("pk_upload_parts");

                    b.ToTable("upload_parts");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Viewing.StaffViewer", b =>
                {
                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset?>("ResumedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("resumed_at");

                    b.Property<DateTimeOffset?>("StoppedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("stopped_at");

                    b.HasKey("AccountId")
                        .HasName("pk_staff_viewers");

                    b.ToTable("staff_viewers");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Viewing.ViewedFile", b =>
                {
                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<Guid>("UploadId")
                        .HasColumnType("uuid")
                        .HasColumnName("upload_id");

                    b.Property<DateTimeOffset>("ViewedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("viewed_at");

                    b.HasKey("AccountId", "UploadId")
                        .HasName("pk_viewed_files");

                    b.HasIndex("ViewedAt")
                        .HasDatabaseName("ix_viewed_files_viewed_at");

                    b.HasIndex("AccountId", "ViewedAt")
                        .HasDatabaseName("ix_viewed_files_account_id_viewed_at");

                    b.ToTable("viewed_files");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Visits.Visit", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<double>("AccuracyMetres")
                        .HasColumnType("double precision")
                        .HasColumnName("accuracy_metres");

                    b.Property<Guid>("FileId")
                        .HasColumnType("uuid")
                        .HasColumnName("file_id");

                    b.Property<Guid>("HoleId")
                        .HasColumnType("uuid")
                        .HasColumnName("hole_id");

                    b.Property<double>("Latitude")
                        .HasColumnType("double precision")
                        .HasColumnName("latitude");

                    b.Property<double>("Longitude")
                        .HasColumnType("double precision")
                        .HasColumnName("longitude");

                    b.Property<DateTimeOffset?>("ProvenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("proven_at");

                    b.Property<string>("Result")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("result");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("seen_at");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<Guid>("VisitorId")
                        .HasColumnType("uuid")
                        .HasColumnName("visitor_id");

                    b.HasKey("Id")
                        .HasName("pk_visits");

                    b.HasIndex("HoleId", "SeenAt")
                        .HasDatabaseName("ix_visits_hole_id_seen_at");

                    b.HasIndex("VisitorId", "FileId")
                        .IsUnique()
                        .HasDatabaseName("ix_visits_visitor_id_file_id");

                    b.ToTable("visits");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Warnings.WrongWarning", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("HoleId")
                        .HasColumnType("uuid")
                        .HasColumnName("hole_id");

                    b.Property<Guid>("RiderId")
                        .HasColumnType("uuid")
                        .HasColumnName("rider_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<DateTimeOffset>("WarnedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("warned_at");

                    b.HasKey("Id")
                        .HasName("pk_wrong_warnings");

                    b.HasIndex("RiderId", "HoleId")
                        .IsUnique()
                        .HasDatabaseName("ix_wrong_warnings_rider_id_hole_id");

                    b.HasIndex("RiderId", "SentAt")
                        .HasDatabaseName("ix_wrong_warnings_rider_id_sent_at");

                    b.ToTable("wrong_warnings");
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

            modelBuilder.Entity("Platform.Evidence.Domain.Reports.Report", b =>
                {
                    b.HasOne("Platform.Evidence.Domain.Reports.Report", null)
                        .WithMany()
                        .HasForeignKey("LeadId")
                        .HasConstraintName("fk_reports_reports_lead_id");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Reports.ReviewDecision", b =>
                {
                    b.HasOne("Platform.Evidence.Domain.Reports.Report", null)
                        .WithMany()
                        .HasForeignKey("ReportId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_review_decisions_reports_report_id");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Training.GuidePicture", b =>
                {
                    b.HasOne("Platform.Evidence.Domain.Training.TrainingPicture", null)
                        .WithMany()
                        .HasForeignKey("PictureId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_guide_pictures_training_pictures_picture_id");
                });

            modelBuilder.Entity("Platform.Evidence.Domain.Uploads.UploadPart", b =>
                {
                    b.HasOne("Platform.Evidence.Domain.Uploads.Upload", null)
                        .WithMany()
                        .HasForeignKey("UploadId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_upload_parts_uploads_upload_id");
                });
        }
    }
}
