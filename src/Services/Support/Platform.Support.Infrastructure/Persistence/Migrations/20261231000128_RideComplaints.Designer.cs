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
    [Migration("20261231000128_RideComplaints")]
    partial class RideComplaints
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.16")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.HasSequence("ticket_numbers")
                .StartsAt(1001L);

            modelBuilder.HasSequence("visit_numbers")
                .StartsAt(101L);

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

            modelBuilder.Entity("Platform.Support.Domain.Alerts.AlertMessage", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AlertId")
                        .HasColumnType("uuid")
                        .HasColumnName("alert_id");

                    b.Property<Guid>("ContactId")
                        .HasColumnType("uuid")
                        .HasColumnName("contact_id");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<byte[]>("NumberContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("number_content");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset?>("SettledAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("settled_at");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<byte[]>("StopContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("stop_content");

                    b.HasKey("Id")
                        .HasName("pk_alert_messages");

                    b.HasIndex("AlertId", "ContactId")
                        .IsUnique()
                        .HasDatabaseName("ix_alert_messages_alert_id_contact_id");

                    b.ToTable("alert_messages");
                });

            modelBuilder.Entity("Platform.Support.Domain.Alerts.AlertStep", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AlertId")
                        .HasColumnType("uuid")
                        .HasColumnName("alert_id");

                    b.Property<DateTimeOffset>("At")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("at");

                    b.Property<Guid?>("By")
                        .HasColumnType("uuid")
                        .HasColumnName("by");

                    b.Property<Guid?>("ContactId")
                        .HasColumnType("uuid")
                        .HasColumnName("contact_id");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_alert_steps");

                    b.HasIndex("AlertId", "At")
                        .HasDatabaseName("ix_alert_steps_alert_id_at");

                    b.ToTable("alert_steps");
                });

            modelBuilder.Entity("Platform.Support.Domain.Alerts.DutyMember", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Language")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("language");

                    b.Property<byte[]>("NumberContent")
                        .HasColumnType("bytea")
                        .HasColumnName("number_content");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("Since")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("since");

                    b.Property<DateTimeOffset>("Until")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("until");

                    b.HasKey("Id")
                        .HasName("pk_duty_members");

                    b.ToTable("duty_members");
                });

            modelBuilder.Entity("Platform.Support.Domain.Alerts.EmergencyAlert", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset?>("ClosedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("closed_at");

                    b.Property<bool>("HasLeft")
                        .HasColumnType("boolean")
                        .HasColumnName("has_left");

                    b.Property<bool>("IsPractice")
                        .HasColumnType("boolean")
                        .HasColumnName("is_practice");

                    b.Property<string>("Language")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("language");

                    b.Property<byte[]>("NoteContent")
                        .HasColumnType("bytea")
                        .HasColumnName("note_content");

                    b.Property<byte[]>("NumberContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("number_content");

                    b.Property<string>("Place")
                        .HasColumnType("jsonb")
                        .HasColumnName("place");

                    b.Property<DateTimeOffset>("RaisedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("raised_at");

                    b.Property<DateTimeOffset>("ReceivedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("received_at");

                    b.Property<string>("Result")
                        .HasColumnType("text")
                        .HasColumnName("result");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Source")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("source");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<DateTimeOffset?>("TakenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("taken_at");

                    b.Property<Guid?>("TakenBy")
                        .HasColumnType("uuid")
                        .HasColumnName("taken_by");

                    b.Property<DateTimeOffset?>("WarnedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("warned_at");

                    b.Property<int>("Warnings")
                        .HasColumnType("integer")
                        .HasColumnName("warnings");

                    b.HasKey("Id")
                        .HasName("pk_emergency_alerts");

                    b.HasIndex("AccountId", "ReceivedAt")
                        .HasDatabaseName("ix_emergency_alerts_account_id_received_at");

                    b.HasIndex("State", "ClosedAt")
                        .HasDatabaseName("ix_emergency_alerts_state_closed_at");

                    b.ToTable("emergency_alerts");
                });

            modelBuilder.Entity("Platform.Support.Domain.Contacts.ContactAsk", b =>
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

                    b.Property<bool>("IsStop")
                        .HasColumnType("boolean")
                        .HasColumnName("is_stop");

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
                        .HasName("pk_contact_asks");

                    b.HasIndex("AccountId", "At")
                        .HasDatabaseName("ix_contact_asks_account_id_at");

                    b.HasIndex("NumberIndex", "At")
                        .HasDatabaseName("ix_contact_asks_number_index_at");

                    b.ToTable("contact_asks");
                });

            modelBuilder.Entity("Platform.Support.Domain.Contacts.EmergencyContact", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset?>("AnsweredAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("answered_at");

                    b.Property<DateTimeOffset>("AskedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("asked_at");

                    b.Property<byte[]>("AskedByContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("asked_by_content");

                    b.Property<byte[]>("CodeContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("code_content");

                    b.Property<DateTimeOffset>("CodeEndsAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("code_ends_at");

                    b.Property<string>("Language")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("language");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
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

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<byte[]>("StopContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("stop_content");

                    b.Property<byte[]>("StopIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("stop_index");

                    b.Property<int>("TriesLeft")
                        .HasColumnType("integer")
                        .HasColumnName("tries_left");

                    b.HasKey("Id")
                        .HasName("pk_emergency_contacts");

                    b.HasIndex("StopIndex")
                        .IsUnique()
                        .HasDatabaseName("ix_emergency_contacts_stop_index");

                    b.HasIndex("AccountId", "NumberIndex")
                        .IsUnique()
                        .HasDatabaseName("ix_emergency_contacts_account_id_number_index");

                    b.ToTable("emergency_contacts");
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

                    b.PrimitiveCollection<string[]>("Roads")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("roads");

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

            modelBuilder.Entity("Platform.Support.Domain.Offices.OfficeVisit", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<byte[]>("AboutContent")
                        .HasColumnType("bytea")
                        .HasColumnName("about_content");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<long>("Number")
                        .HasColumnType("bigint")
                        .HasColumnName("number");

                    b.Property<Guid>("OfficeId")
                        .HasColumnType("uuid")
                        .HasColumnName("office_id");

                    b.Property<string>("Reason")
                        .HasColumnType("text")
                        .HasColumnName("reason");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("StartsAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("starts_at");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.HasKey("Id")
                        .HasName("pk_office_visits");

                    b.HasIndex("Number")
                        .IsUnique()
                        .HasDatabaseName("ix_office_visits_number");

                    b.HasIndex("AccountId", "StartsAt")
                        .HasDatabaseName("ix_office_visits_account_id_starts_at");

                    b.HasIndex("OfficeId", "StartsAt")
                        .HasDatabaseName("ix_office_visits_office_id_starts_at");

                    b.ToTable("office_visits");
                });

            modelBuilder.Entity("Platform.Support.Domain.Offices.SupportOffice", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Address")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("address");

                    b.PrimitiveCollection<DateOnly[]>("ClosedOn")
                        .IsRequired()
                        .HasColumnType("date[]")
                        .HasColumnName("closed_on");

                    b.Property<string>("Hours")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("hours");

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
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.Property<int>("VisitsAtOnce")
                        .HasColumnType("integer")
                        .HasColumnName("visits_at_once");

                    b.HasKey("Id")
                        .HasName("pk_support_offices");

                    b.ToTable("support_offices");
                });

            modelBuilder.Entity("Platform.Support.Domain.Safety.SafetyQuestion", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<string>("Answer")
                        .HasColumnType("text")
                        .HasColumnName("answer");

                    b.Property<DateTimeOffset?>("AnsweredAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("answered_at");

                    b.Property<DateTimeOffset>("AskedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("asked_at");

                    b.Property<bool>("IsClosed")
                        .HasColumnType("boolean")
                        .HasColumnName("is_closed");

                    b.Property<bool>("IsCustomer")
                        .HasColumnType("boolean")
                        .HasColumnName("is_customer");

                    b.Property<bool>("IsSettled")
                        .HasColumnType("boolean")
                        .HasColumnName("is_settled");

                    b.Property<Guid>("Number")
                        .HasColumnType("uuid")
                        .HasColumnName("number");

                    b.Property<byte[]>("NumberContent")
                        .HasColumnType("bytea")
                        .HasColumnName("number_content");

                    b.Property<string>("Place")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("place");

                    b.Property<string>("Reason")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("reason");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset?>("SeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("seen_at");

                    b.Property<Guid>("TripId")
                        .HasColumnType("uuid")
                        .HasColumnName("trip_id");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_safety_questions");

                    b.HasIndex("TripId")
                        .HasDatabaseName("ix_safety_questions_trip_id");

                    b.HasIndex("AccountId", "AskedAt")
                        .HasDatabaseName("ix_safety_questions_account_id_asked_at");

                    b.HasIndex("IsSettled", "AskedAt")
                        .HasDatabaseName("ix_safety_questions_is_settled_asked_at");

                    b.HasIndex("Number", "IsCustomer")
                        .IsUnique()
                        .HasDatabaseName("ix_safety_questions_number_is_customer");

                    b.ToTable("safety_questions");
                });

            modelBuilder.Entity("Platform.Support.Domain.Sharing.ShareChoice", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("ChosenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("chosen_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.Property<string>("Wish")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("wish");

                    b.HasKey("Id")
                        .HasName("pk_share_choices");

                    b.ToTable("share_choices");
                });

            modelBuilder.Entity("Platform.Support.Domain.Sharing.ShareMessage", b =>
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

                    b.Property<byte[]>("CodeContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("code_content");

                    b.Property<Guid>("ContactId")
                        .HasColumnType("uuid")
                        .HasColumnName("contact_id");

                    b.Property<string>("Language")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("language");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset?>("SettledAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("settled_at");

                    b.Property<Guid>("TripId")
                        .HasColumnType("uuid")
                        .HasColumnName("trip_id");

                    b.Property<bool>("WasSent")
                        .HasColumnType("boolean")
                        .HasColumnName("was_sent");

                    b.HasKey("Id")
                        .HasName("pk_share_messages");

                    b.HasIndex("AccountId")
                        .HasDatabaseName("ix_share_messages_account_id");

                    b.HasIndex("At")
                        .HasDatabaseName("ix_share_messages_at");

                    b.HasIndex("TripId", "ContactId")
                        .IsUnique()
                        .HasDatabaseName("ix_share_messages_trip_id_contact_id");

                    b.ToTable("share_messages");
                });

            modelBuilder.Entity("Platform.Support.Domain.Tickets.SupportMember", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_support_members");

                    b.ToTable("support_members");
                });

            modelBuilder.Entity("Platform.Support.Domain.Tickets.SupportTicket", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset?>("AnswerBy")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("answer_by");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<DateTimeOffset?>("ClosedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("closed_at");

                    b.Property<string>("Complaint")
                        .HasColumnType("text")
                        .HasColumnName("complaint");

                    b.Property<Guid?>("DecidedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("decided_by");

                    b.Property<bool>("HasLeft")
                        .HasColumnType("boolean")
                        .HasColumnName("has_left");

                    b.Property<Guid?>("InCharge")
                        .HasColumnType("uuid")
                        .HasColumnName("in_charge");

                    b.Property<bool>("IsSecondLook")
                        .HasColumnType("boolean")
                        .HasColumnName("is_second_look");

                    b.Property<bool>("IsSerious")
                        .HasColumnType("boolean")
                        .HasColumnName("is_serious");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<DateTimeOffset?>("LateAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("late_at");

                    b.Property<long>("Number")
                        .HasColumnType("bigint")
                        .HasColumnName("number");

                    b.Property<byte[]>("NumberContent")
                        .HasColumnType("bytea")
                        .HasColumnName("number_content");

                    b.Property<DateTimeOffset>("OpenedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("opened_at");

                    b.Property<Guid?>("OtherId")
                        .HasColumnType("uuid")
                        .HasColumnName("other_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid?>("TripId")
                        .HasColumnType("uuid")
                        .HasColumnName("trip_id");

                    b.HasKey("Id")
                        .HasName("pk_tickets");

                    b.HasIndex("Number")
                        .IsUnique()
                        .HasDatabaseName("ix_tickets_number");

                    b.HasIndex("OtherId")
                        .HasDatabaseName("ix_tickets_other_id");

                    b.HasIndex("AccountId", "OpenedAt")
                        .HasDatabaseName("ix_tickets_account_id_opened_at");

                    b.HasIndex("State", "AnswerBy")
                        .HasDatabaseName("ix_tickets_state_answer_by");

                    b.ToTable("tickets");
                });

            modelBuilder.Entity("Platform.Support.Domain.Tickets.TicketMessage", b =>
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

                    b.Property<bool>("IsFromTeam")
                        .HasColumnType("boolean")
                        .HasColumnName("is_from_team");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<byte[]>("TextContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("text_content");

                    b.Property<Guid>("TicketId")
                        .HasColumnType("uuid")
                        .HasColumnName("ticket_id");

                    b.HasKey("Id")
                        .HasName("pk_ticket_messages");

                    b.HasIndex("TicketId")
                        .HasDatabaseName("ix_ticket_messages_ticket_id");

                    b.HasIndex("By", "At")
                        .HasDatabaseName("ix_ticket_messages_by_at");

                    b.ToTable("ticket_messages");
                });

            modelBuilder.Entity("Platform.Support.Domain.Tickets.TicketStep", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("At")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("at");

                    b.Property<Guid?>("By")
                        .HasColumnType("uuid")
                        .HasColumnName("by");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<Guid>("TicketId")
                        .HasColumnType("uuid")
                        .HasColumnName("ticket_id");

                    b.Property<Guid?>("To")
                        .HasColumnType("uuid")
                        .HasColumnName("to");

                    b.HasKey("Id")
                        .HasName("pk_ticket_steps");

                    b.HasIndex("TicketId", "At")
                        .HasDatabaseName("ix_ticket_steps_ticket_id_at");

                    b.ToTable("ticket_steps");
                });

            modelBuilder.Entity("Platform.Support.Domain.Alerts.AlertMessage", b =>
                {
                    b.HasOne("Platform.Support.Domain.Alerts.EmergencyAlert", null)
                        .WithMany()
                        .HasForeignKey("AlertId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_alert_messages_emergency_alerts_alert_id");
                });

            modelBuilder.Entity("Platform.Support.Domain.Alerts.AlertStep", b =>
                {
                    b.HasOne("Platform.Support.Domain.Alerts.EmergencyAlert", null)
                        .WithMany()
                        .HasForeignKey("AlertId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_alert_steps_emergency_alerts_alert_id");
                });

            modelBuilder.Entity("Platform.Support.Domain.Offices.OfficeVisit", b =>
                {
                    b.HasOne("Platform.Support.Domain.Offices.SupportOffice", null)
                        .WithMany()
                        .HasForeignKey("OfficeId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_office_visits_support_offices_office_id");
                });

            modelBuilder.Entity("Platform.Support.Domain.Tickets.TicketMessage", b =>
                {
                    b.HasOne("Platform.Support.Domain.Tickets.SupportTicket", null)
                        .WithMany()
                        .HasForeignKey("TicketId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_ticket_messages_tickets_ticket_id");
                });

            modelBuilder.Entity("Platform.Support.Domain.Tickets.TicketStep", b =>
                {
                    b.HasOne("Platform.Support.Domain.Tickets.SupportTicket", null)
                        .WithMany()
                        .HasForeignKey("TicketId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_ticket_steps_tickets_ticket_id");
                });
        }
    }
}
