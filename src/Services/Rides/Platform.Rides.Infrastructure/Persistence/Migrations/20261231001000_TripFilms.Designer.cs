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
    [Migration("20261231001000_TripFilms")]
    partial class TripFilms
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

            modelBuilder.Entity("Platform.Rides.Domain.Fines.CancelRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("At")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("at");

                    b.Property<string>("By")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("by");

                    b.Property<string>("Cause")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("cause");

                    b.Property<Guid?>("CountsFor")
                        .HasColumnType("uuid")
                        .HasColumnName("counts_for");

                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid")
                        .HasColumnName("customer_id");

                    b.Property<string>("Decision")
                        .HasColumnType("jsonb")
                        .HasColumnName("decision");

                    b.Property<long>("FinePaisa")
                        .HasColumnType("bigint")
                        .HasColumnName("fine_paisa");

                    b.Property<bool>("HadTravelled")
                        .HasColumnType("boolean")
                        .HasColumnName("had_travelled");

                    b.Property<bool>("IsSamePair")
                        .HasColumnType("boolean")
                        .HasColumnName("is_same_pair");

                    b.Property<bool>("NeedsLook")
                        .HasColumnType("boolean")
                        .HasColumnName("needs_look");

                    b.Property<string>("Reason")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("reason");

                    b.Property<Guid>("RiderId")
                        .HasColumnType("uuid")
                        .HasColumnName("rider_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<Guid>("TripId")
                        .HasColumnType("uuid")
                        .HasColumnName("trip_id");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_cancel_records");

                    b.HasIndex("CountsFor", "At")
                        .HasDatabaseName("ix_cancel_records_counts_for_at");

                    b.HasIndex("CustomerId", "RiderId")
                        .HasDatabaseName("ix_cancel_records_customer_id_rider_id");

                    b.HasIndex(new[] { "At" }, "to_look_at")
                        .HasDatabaseName("to_look_at")
                        .HasFilter("needs_look");

                    b.ToTable("cancel_records");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Fines.Fine", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<Guid?>("CarriedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("carried_by");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<string>("Gift")
                        .HasColumnType("jsonb")
                        .HasColumnName("gift");

                    b.Property<DateTimeOffset>("GivenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("given_at");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<string>("Person")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("person");

                    b.Property<string>("Question")
                        .HasColumnType("jsonb")
                        .HasColumnName("question");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid>("TripId")
                        .HasColumnType("uuid")
                        .HasColumnName("trip_id");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_fines");

                    b.HasIndex("AccountId")
                        .HasDatabaseName("ix_fines_account_id");

                    b.HasIndex("CarriedBy")
                        .HasDatabaseName("ix_fines_carried_by");

                    b.ToTable("fines");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Fines.FineCredit", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<Guid?>("CarriedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("carried_by");

                    b.Property<Guid>("FineId")
                        .HasColumnType("uuid")
                        .HasColumnName("fine_id");

                    b.Property<DateTimeOffset>("GivenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("given_at");

                    b.Property<bool>("IsAdvance")
                        .HasColumnType("boolean")
                        .HasColumnName("is_advance");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<string>("Reason")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("reason");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_fine_credits");

                    b.HasIndex("AccountId")
                        .HasDatabaseName("ix_fine_credits_account_id");

                    b.HasIndex("CarriedBy")
                        .HasDatabaseName("ix_fine_credits_carried_by");

                    b.HasIndex("FineId", "Reason")
                        .IsUnique()
                        .HasDatabaseName("ix_fine_credits_fine_id_reason");

                    b.ToTable("fine_credits");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Fines.Pause", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("GivenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("given_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Times")
                        .HasColumnType("integer")
                        .HasColumnName("times");

                    b.Property<DateTimeOffset>("Until")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("until");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_pauses");

                    b.HasIndex("Until")
                        .HasDatabaseName("ix_pauses_until");

                    b.ToTable("pauses");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Offers.Avoidance", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset>("At")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("at");

                    b.Property<Guid>("OtherId")
                        .HasColumnType("uuid")
                        .HasColumnName("other_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_avoidances");

                    b.HasIndex("OtherId")
                        .HasDatabaseName("ix_avoidances_other_id");

                    b.HasIndex("AccountId", "OtherId")
                        .IsUnique()
                        .HasDatabaseName("ix_avoidances_account_id_other_id");

                    b.ToTable("avoidances");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Offers.Offer", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("EndsAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ends_at");

                    b.Property<int>("Metres")
                        .HasColumnType("integer")
                        .HasColumnName("metres");

                    b.Property<Guid>("RiderId")
                        .HasColumnType("uuid")
                        .HasColumnName("rider_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Seconds")
                        .HasColumnType("integer")
                        .HasColumnName("seconds");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid>("TripId")
                        .HasColumnType("uuid")
                        .HasColumnName("trip_id");

                    b.HasKey("Id")
                        .HasName("pk_offers");

                    b.HasIndex("TripId")
                        .HasDatabaseName("ix_offers_trip_id");

                    b.HasIndex(new[] { "RiderId" }, "waiting_of_rider")
                        .IsUnique()
                        .HasDatabaseName("waiting_of_rider")
                        .HasFilter("state = 'Waiting'");

                    b.HasIndex(new[] { "TripId" }, "waiting_of_trip")
                        .IsUnique()
                        .HasDatabaseName("waiting_of_trip")
                        .HasFilter("state = 'Waiting'");

                    b.ToTable("offers");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Prices.FixedPrice", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Area")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("area");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Special")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("special");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_fixed_prices");

                    b.ToTable("fixed_prices");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Prices.PriceRule", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AreaId")
                        .HasColumnType("uuid")
                        .HasColumnName("area_id");

                    b.Property<string>("Busy")
                        .HasColumnType("jsonb")
                        .HasColumnName("busy");

                    b.Property<string>("Details")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("details");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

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
                        .HasName("pk_price_rules");

                    b.HasIndex("AreaId", "Kind")
                        .IsUnique()
                        .HasDatabaseName("ix_price_rules_area_id_kind");

                    b.ToTable("price_rules");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Prices.Quote", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<string>("Content")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("content");

                    b.Property<DateTimeOffset>("MadeAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("made_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("ValidUntil")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("valid_until");

                    b.HasKey("Id")
                        .HasName("pk_quotes");

                    b.HasIndex("ValidUntil")
                        .HasDatabaseName("ix_quotes_valid_until");

                    b.HasIndex("AccountId", "MadeAt")
                        .HasDatabaseName("ix_quotes_account_id_made_at");

                    b.ToTable("quotes");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Ratings.Rating", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("About")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("about");

                    b.Property<Guid>("AboutId")
                        .HasColumnType("uuid")
                        .HasColumnName("about_id");

                    b.Property<DateTimeOffset>("At")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("at");

                    b.Property<Guid?>("ById")
                        .HasColumnType("uuid")
                        .HasColumnName("by_id");

                    b.PrimitiveCollection<string[]>("Choices")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("choices");

                    b.Property<bool>("NeedsLook")
                        .HasColumnType("boolean")
                        .HasColumnName("needs_look");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("ShowsAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("shows_at");

                    b.Property<int>("Stars")
                        .HasColumnType("integer")
                        .HasColumnName("stars");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid>("TripId")
                        .HasColumnType("uuid")
                        .HasColumnName("trip_id");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_ratings");

                    b.HasIndex("ById")
                        .HasDatabaseName("ix_ratings_by_id");

                    b.HasIndex("TripId", "About")
                        .IsUnique()
                        .HasDatabaseName("ix_ratings_trip_id_about");

                    b.HasIndex("AboutId", "About", "ShowsAt")
                        .HasDatabaseName("ix_ratings_about_id_about_shows_at");

                    b.HasIndex(new[] { "At" }, "ratings_to_look_at")
                        .HasDatabaseName("ratings_to_look_at")
                        .HasFilter("needs_look");

                    b.ToTable("ratings");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Trips.CheckCase", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Rule")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("rule");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_check_cases");

                    b.ToTable("check_cases");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Trips.Customer", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<int>("CheckVersion")
                        .HasColumnType("integer")
                        .HasColumnName("check_version");

                    b.Property<bool>("IsChecked")
                        .HasColumnType("boolean")
                        .HasColumnName("is_checked");

                    b.Property<bool?>("IsWoman")
                        .HasColumnType("boolean")
                        .HasColumnName("is_woman");

                    b.Property<int>("Rides")
                        .HasColumnType("integer")
                        .HasColumnName("rides");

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
                        .HasName("pk_customers");

                    b.ToTable("customers");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Trips.Trip", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("AcceptedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("accepted_at");

                    b.Property<string>("Approach")
                        .HasColumnType("jsonb")
                        .HasColumnName("approach");

                    b.Property<DateTimeOffset?>("ArrivedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("arrived_at");

                    b.Property<DateTimeOffset>("BookedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("booked_at");

                    b.Property<string>("CancelAnswers")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("cancel_answers");

                    b.Property<string>("Cancels")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("cancels");

                    b.Property<string>("Change")
                        .HasColumnType("jsonb")
                        .HasColumnName("change");

                    b.Property<int>("Changes")
                        .HasColumnType("integer")
                        .HasColumnName("changes");

                    b.Property<DateTimeOffset?>("ClosedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("closed_at");

                    b.Property<byte[]>("CodeContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("code_content");

                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid")
                        .HasColumnName("customer_id");

                    b.Property<DateTimeOffset?>("CustomerPaidAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("customer_paid_at");

                    b.Property<string>("Ending")
                        .HasColumnType("jsonb")
                        .HasColumnName("ending");

                    b.Property<DateTimeOffset?>("ExpectedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("expected_at");

                    b.Property<string>("Extras")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("extras");

                    b.Property<Guid?>("FilmedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("filmed_by");

                    b.Property<DateTimeOffset?>("FilmedSince")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("filmed_since");

                    b.Property<DateTimeOffset?>("FreeUntil")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("free_until");

                    b.Property<string>("Hints")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("hints");

                    b.Property<int>("NewCodes")
                        .HasColumnType("integer")
                        .HasColumnName("new_codes");

                    b.Property<string>("PayWay")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("pay_way");

                    b.Property<int>("PickupMetres")
                        .HasColumnType("integer")
                        .HasColumnName("pickup_metres");

                    b.Property<string>("Plan")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("plan");

                    b.Property<Guid>("QuoteId")
                        .HasColumnType("uuid")
                        .HasColumnName("quote_id");

                    b.Property<DateTimeOffset?>("RematchAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("rematch_at");

                    b.Property<DateTimeOffset?>("RiderGotCashAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("rider_got_cash_at");

                    b.Property<Guid?>("RiderId")
                        .HasColumnType("uuid")
                        .HasColumnName("rider_id");

                    b.Property<int>("Riders")
                        .HasColumnType("integer")
                        .HasColumnName("riders");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SearchUntil")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("search_until");

                    b.Property<DateTimeOffset?>("StartedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("started_at");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<string>("Steps")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("steps");

                    b.Property<string>("Traveller")
                        .HasColumnType("jsonb")
                        .HasColumnName("traveller");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.Property<string>("Wishes")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("wishes");

                    b.Property<int>("WrongCodes")
                        .HasColumnType("integer")
                        .HasColumnName("wrong_codes");

                    b.HasKey("Id")
                        .HasName("pk_trips");

                    b.HasIndex("QuoteId")
                        .IsUnique()
                        .HasDatabaseName("ix_trips_quote_id");

                    b.HasIndex("CustomerId", "BookedAt")
                        .HasDatabaseName("ix_trips_customer_id_booked_at");

                    b.HasIndex("RiderId", "AcceptedAt")
                        .HasDatabaseName("ix_trips_rider_id_accepted_at");

                    b.HasIndex(new[] { "RematchAt" }, "late")
                        .HasDatabaseName("late")
                        .HasFilter("state = 'Accepted'");

                    b.HasIndex(new[] { "RiderId" }, "open_of_rider")
                        .IsUnique()
                        .HasDatabaseName("open_of_rider")
                        .HasFilter("rider_id is not null and state in ('Accepted', 'Arrived', 'Riding')");

                    b.HasIndex(new[] { "BookedAt" }, "searching")
                        .HasDatabaseName("searching")
                        .HasFilter("state = 'Searching'");

                    b.HasIndex(new[] { "RiderGotCashAt" }, "unsettled")
                        .HasDatabaseName("unsettled")
                        .HasFilter("state = 'Finished'");

                    b.ToTable("trips");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Work.Rider", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Choices")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("choices");

                    b.Property<string>("Home")
                        .HasColumnType("jsonb")
                        .HasColumnName("home");

                    b.Property<bool>("IsOnline")
                        .HasColumnType("boolean")
                        .HasColumnName("is_online");

                    b.Property<long>("Metres")
                        .HasColumnType("bigint")
                        .HasColumnName("metres");

                    b.Property<DateTimeOffset?>("OfflineSince")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("offline_since");

                    b.Property<DateTimeOffset?>("OnlineSince")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("online_since");

                    b.Property<Guid?>("PhoneSession")
                        .HasColumnType("uuid")
                        .HasColumnName("phone_session");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset?>("SeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("seen_at");

                    b.Property<string>("Standing")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("standing");

                    b.Property<int>("Trips")
                        .HasColumnType("integer")
                        .HasColumnName("trips");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.Property<TimeSpan>("WorkedBefore")
                        .HasColumnType("interval")
                        .HasColumnName("worked_before");

                    b.HasKey("Id")
                        .HasName("pk_riders");

                    b.HasIndex("SeenAt")
                        .HasDatabaseName("ix_riders_seen_at")
                        .HasFilter("is_online");

                    b.ToTable("riders");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Work.RiskNotice", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Corners")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("corners");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Text")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("text");

                    b.Property<DateTimeOffset>("Until")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("until");

                    b.HasKey("Id")
                        .HasName("pk_risk_notices");

                    b.HasIndex("Until")
                        .HasDatabaseName("ix_risk_notices_until");

                    b.ToTable("risk_notices");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Work.StreetCode", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Code")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("code");

                    b.Property<DateTimeOffset>("GoodUntil")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("good_until");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_street_codes");

                    b.HasIndex("Code")
                        .HasDatabaseName("ix_street_codes_code");

                    b.ToTable("street_codes");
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

            modelBuilder.Entity("Platform.Rides.Domain.Offers.Offer", b =>
                {
                    b.HasOne("Platform.Rides.Domain.Trips.Trip", null)
                        .WithMany()
                        .HasForeignKey("TripId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_offers_trips_trip_id");
                });

            modelBuilder.Entity("Platform.Rides.Domain.Prices.PriceRule", b =>
                {
                    b.HasOne("Platform.Rides.Domain.Areas.RideArea", null)
                        .WithMany()
                        .HasForeignKey("AreaId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_price_rules_ride_areas_area_id");
                });
        }
    }
}
