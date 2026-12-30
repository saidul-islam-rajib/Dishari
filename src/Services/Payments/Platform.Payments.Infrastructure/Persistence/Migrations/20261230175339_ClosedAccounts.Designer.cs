using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Payments.Infrastructure.Persistence;


namespace Platform.Payments.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(PaymentsContext))]
    [Migration("20261230175339_ClosedAccounts")]
    partial class ClosedAccounts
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

            modelBuilder.Entity("Platform.Payments.Domain.Bank.BankLine", b =>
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

                    b.Property<string>("BankNumber")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("bank_number");

                    b.Property<DateOnly>("Day")
                        .HasColumnType("date")
                        .HasColumnName("day");

                    b.Property<DateTimeOffset?>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<Guid?>("DecidedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("decided_by");

                    b.Property<string>("Note")
                        .HasColumnType("text")
                        .HasColumnName("note");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid?>("SubjectId")
                        .HasColumnType("uuid")
                        .HasColumnName("subject_id");

                    b.Property<string>("Text")
                        .IsRequired()
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("text");

                    b.HasKey("Id")
                        .HasName("pk_bank_lines");

                    b.HasIndex("BankNumber")
                        .IsUnique()
                        .HasDatabaseName("ix_bank_lines_bank_number");

                    b.HasIndex("Note")
                        .IsUnique()
                        .HasDatabaseName("ix_bank_lines_note");

                    b.HasIndex("State", "Day")
                        .HasDatabaseName("ix_bank_lines_state_day");

                    b.ToTable("bank_lines");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Book.Booking", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("BookedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("booked_at");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<Guid>("SubjectId")
                        .HasColumnType("uuid")
                        .HasColumnName("subject_id");

                    b.Property<string>("SubjectKind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("subject_kind");

                    b.HasKey("Id")
                        .HasName("pk_bookings");

                    b.HasIndex("BookedAt")
                        .HasDatabaseName("ix_bookings_booked_at");

                    b.HasIndex("SubjectKind", "SubjectId", "Kind")
                        .IsUnique()
                        .HasDatabaseName("ix_bookings_subject_kind_subject_id_kind");

                    b.ToTable("bookings");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Book.BookingLine", b =>
                {
                    b.Property<Guid>("BookingId")
                        .HasColumnType("uuid")
                        .HasColumnName("booking_id");

                    b.Property<int>("Number")
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.Property<Guid?>("Owner")
                        .HasColumnType("uuid")
                        .HasColumnName("owner");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<string>("Purpose")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("purpose");

                    b.HasKey("BookingId", "Number")
                        .HasName("pk_booking_lines");

                    b.HasIndex("Purpose", "Owner")
                        .HasDatabaseName("ix_booking_lines_purpose_owner");

                    NpgsqlIndexBuilderExtensions.IncludeProperties(b.HasIndex("Purpose", "Owner"), new[] { "Paisa" });

                    b.ToTable("booking_lines");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Cards.SavedCard", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<int>("Asked")
                        .HasColumnType("integer")
                        .HasColumnName("asked");

                    b.Property<byte[]>("CodeContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("code_content");

                    b.Property<byte[]>("CodeIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("code_index");

                    b.Property<string>("LastDigits")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("last_digits");

                    b.Property<DateTimeOffset?>("NextAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("next_at");

                    b.Property<DateTimeOffset?>("RemovedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("removed_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SavedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("saved_at");

                    b.Property<string>("Way")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("way");

                    b.HasKey("Id")
                        .HasName("pk_saved_cards");

                    b.HasIndex("NextAt")
                        .HasDatabaseName("ix_saved_cards_next_at");

                    b.HasIndex("AccountId", "CodeIndex")
                        .IsUnique()
                        .HasDatabaseName("ix_saved_cards_account_id_code_index")
                        .HasFilter("removed_at is null");

                    b.ToTable("saved_cards");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Charges.Charge", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<DateTimeOffset>("LastMoment")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_moment");

                    b.Property<DateTimeOffset>("MadeAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("made_at");

                    b.Property<Guid>("OrderId")
                        .HasColumnType("uuid")
                        .HasColumnName("order_id");

                    b.Property<Guid?>("PaidBy")
                        .HasColumnType("uuid")
                        .HasColumnName("paid_by");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<Guid>("PayerId")
                        .HasColumnType("uuid")
                        .HasColumnName("payer_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<string>("Way")
                        .HasColumnType("text")
                        .HasColumnName("way");

                    b.HasKey("Id")
                        .HasName("pk_charges");

                    b.HasIndex("PayerId", "MadeAt")
                        .HasDatabaseName("ix_charges_payer_id_made_at");

                    b.HasIndex("State", "LastMoment")
                        .HasDatabaseName("ix_charges_state_last_moment");

                    b.HasIndex("Kind", "OrderId", "PayerId")
                        .IsUnique()
                        .HasDatabaseName("ix_charges_kind_order_id_payer_id");

                    b.ToTable("charges");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Charges.ChargeTry", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<int>("Asked")
                        .HasColumnType("integer")
                        .HasColumnName("asked");

                    b.Property<DateTimeOffset?>("AskedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("asked_at");

                    b.Property<bool>("ByHand")
                        .HasColumnType("boolean")
                        .HasColumnName("by_hand");

                    b.Property<Guid>("ChargeId")
                        .HasColumnType("uuid")
                        .HasColumnName("charge_id");

                    b.Property<string>("CompanyNumber")
                        .HasColumnType("text")
                        .HasColumnName("company_number");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<bool>("KeepsCard")
                        .HasColumnType("boolean")
                        .HasColumnName("keeps_card");

                    b.Property<DateTimeOffset>("MadeAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("made_at");

                    b.Property<DateTimeOffset?>("NextAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("next_at");

                    b.Property<long>("Received")
                        .HasColumnType("bigint")
                        .HasColumnName("received");

                    b.Property<string>("Reference")
                        .HasColumnType("text")
                        .HasColumnName("reference");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<string>("Way")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("way");

                    b.HasKey("Id")
                        .HasName("pk_charge_tries");

                    b.HasIndex("ChargeId")
                        .HasDatabaseName("ix_charge_tries_charge_id");

                    b.HasIndex("CompanyNumber")
                        .IsUnique()
                        .HasDatabaseName("ix_charge_tries_company_number");

                    b.HasIndex("NextAt")
                        .HasDatabaseName("ix_charge_tries_next_at");

                    b.HasIndex("Reference")
                        .IsUnique()
                        .HasDatabaseName("ix_charge_tries_reference");

                    b.ToTable("charge_tries");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Checks.CheckedDay", b =>
                {
                    b.Property<DateOnly>("Day")
                        .HasColumnType("date")
                        .HasColumnName("day");

                    b.Property<DateTimeOffset>("CheckedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("checked_at");

                    b.Property<int>("Differences")
                        .HasColumnType("integer")
                        .HasColumnName("differences");

                    b.Property<int>("Payments")
                        .HasColumnType("integer")
                        .HasColumnName("payments");

                    b.HasKey("Day")
                        .HasName("pk_checked_days");

                    b.ToTable("checked_days");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Checks.Difference", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<long>("BookPaisa")
                        .HasColumnType("bigint")
                        .HasColumnName("book_paisa");

                    b.Property<DateTimeOffset?>("ClosedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("closed_at");

                    b.Property<Guid?>("ClosedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("closed_by");

                    b.Property<DateOnly>("Day")
                        .HasColumnType("date")
                        .HasColumnName("day");

                    b.Property<DateTimeOffset>("FoundAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("found_at");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<long>("OtherPaisa")
                        .HasColumnType("bigint")
                        .HasColumnName("other_paisa");

                    b.Property<string>("Reason")
                        .HasColumnType("text")
                        .HasColumnName("reason");

                    b.Property<string>("Reference")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("reference");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_differences");

                    b.HasIndex("Day")
                        .HasDatabaseName("ix_differences_day")
                        .HasFilter("closed_at is null");

                    b.HasIndex("Reference")
                        .IsUnique()
                        .HasDatabaseName("ix_differences_reference");

                    b.ToTable("differences");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Checks.MoneyStand", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<bool>("IsLow")
                        .HasColumnType("boolean")
                        .HasColumnName("is_low");

                    b.HasKey("Id")
                        .HasName("pk_money_stands");

                    b.ToTable("money_stands");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Company.CompanyAccount", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("AskedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("asked_at");

                    b.Property<Guid>("AskedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("asked_by");

                    b.Property<string>("Bank")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("bank");

                    b.Property<byte[]>("Content")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("content");

                    b.Property<DateTimeOffset?>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<Guid?>("DecidedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("decided_by");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<DateTimeOffset?>("InUseAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("in_use_at");

                    b.Property<string>("LastDigits")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("last_digits");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.HasKey("Id")
                        .HasName("pk_company_accounts");

                    b.HasIndex("State")
                        .IsUnique()
                        .HasDatabaseName("ix_company_accounts_state")
                        .HasFilter("state = 'InUse'");

                    b.ToTable("company_accounts");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Debts.DebtStand", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<bool>("IsOver")
                        .HasColumnType("boolean")
                        .HasColumnName("is_over");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_debt_stands");

                    b.ToTable("debt_stands");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Earnings.EarnerFine", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("EarnerId")
                        .HasColumnType("uuid")
                        .HasColumnName("earner_id");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<DateTimeOffset>("GivenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("given_at");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.HasKey("Id")
                        .HasName("pk_earner_fines");

                    b.HasIndex("EarnerId", "State", "GivenAt")
                        .HasDatabaseName("ix_earner_fines_earner_id_state_given_at");

                    b.ToTable("earner_fines");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Earnings.FinishedOrder", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("BookedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("booked_at");

                    b.Property<Guid?>("CampaignId")
                        .HasColumnType("uuid")
                        .HasColumnName("campaign_id");

                    b.Property<string>("Check")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("check");

                    b.Property<Guid>("EarnerId")
                        .HasColumnType("uuid")
                        .HasColumnName("earner_id");

                    b.Property<long>("FinesPaisa")
                        .HasColumnType("bigint")
                        .HasColumnName("fines_paisa");

                    b.Property<DateTimeOffset>("FinishedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("finished_at");

                    b.Property<bool>("IsCash")
                        .HasColumnType("boolean")
                        .HasColumnName("is_cash");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<Guid>("OrderId")
                        .HasColumnType("uuid")
                        .HasColumnName("order_id");

                    b.Property<Guid>("PayerId")
                        .HasColumnType("uuid")
                        .HasColumnName("payer_id");

                    b.Property<Guid?>("PayoutId")
                        .HasColumnType("uuid")
                        .HasColumnName("payout_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.ComplexProperty(typeof(Dictionary<string, object>), "Parts", "Platform.Payments.Domain.Earnings.FinishedOrder.Parts#Parts", b1 =>
                        {
                            b1.IsRequired();

                            b1.Property<long>("CompanyPart")
                                .HasColumnType("bigint")
                                .HasColumnName("company_part");

                            b1.Property<long>("Fee")
                                .HasColumnType("bigint")
                                .HasColumnName("fee");

                            b1.Property<long>("FineCredit")
                                .HasColumnType("bigint")
                                .HasColumnName("fine_credit");

                            b1.Property<long>("Price")
                                .HasColumnType("bigint")
                                .HasColumnName("price");

                            b1.Property<long>("Tip")
                                .HasColumnType("bigint")
                                .HasColumnName("tip");
                        });

                    b.HasKey("Id")
                        .HasName("pk_finished_orders");

                    b.HasIndex("PayoutId")
                        .HasDatabaseName("ix_finished_orders_payout_id");

                    b.HasIndex("EarnerId", "FinishedAt")
                        .HasDatabaseName("ix_finished_orders_earner_id_finished_at");

                    b.HasIndex("Kind", "OrderId")
                        .IsUnique()
                        .HasDatabaseName("ix_finished_orders_kind_order_id");

                    b.HasIndex("PayerId", "FinishedAt")
                        .HasDatabaseName("ix_finished_orders_payer_id_finished_at");

                    b.ToTable("finished_orders");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Earnings.PayerFine", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid?>("GoesTo")
                        .HasColumnType("uuid")
                        .HasColumnName("goes_to");

                    b.Property<Guid>("OrderId")
                        .HasColumnType("uuid")
                        .HasColumnName("order_id");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<Guid?>("PayoutId")
                        .HasColumnType("uuid")
                        .HasColumnName("payout_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<long>("SharePaisa")
                        .HasColumnType("bigint")
                        .HasColumnName("share_paisa");

                    b.Property<DateTimeOffset?>("TakenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("taken_at");

                    b.HasKey("Id")
                        .HasName("pk_payer_fines");

                    b.HasIndex("OrderId")
                        .HasDatabaseName("ix_payer_fines_order_id");

                    b.HasIndex("PayoutId")
                        .HasDatabaseName("ix_payer_fines_payout_id");

                    b.HasIndex("GoesTo", "TakenAt")
                        .HasDatabaseName("ix_payer_fines_goes_to_taken_at");

                    b.ToTable("payer_fines");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Leaving.ClosedAccount", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("ClosedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("closed_at");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_closed_accounts");

                    b.HasIndex("ClosedAt")
                        .HasDatabaseName("ix_closed_accounts_closed_at")
                        .HasFilter("ended_at is null");

                    b.ToTable("closed_accounts");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Payouts.Payout", b =>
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

                    b.Property<bool>("IsAsked")
                        .HasColumnType("boolean")
                        .HasColumnName("is_asked");

                    b.Property<string>("LastDigits")
                        .HasColumnType("text")
                        .HasColumnName("last_digits");

                    b.Property<DateTimeOffset>("MadeAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("made_at");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<Guid?>("PlaceId")
                        .HasColumnType("uuid")
                        .HasColumnName("place_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<string>("Way")
                        .HasColumnType("text")
                        .HasColumnName("way");

                    b.HasKey("Id")
                        .HasName("pk_payouts");

                    b.HasIndex("AccountId")
                        .IsUnique()
                        .HasDatabaseName("one_living_payout")
                        .HasFilter("state in ('Approval', 'Sending')");

                    b.HasIndex("AccountId", "MadeAt")
                        .HasDatabaseName("ix_payouts_account_id_made_at");

                    b.HasIndex("State", "MadeAt")
                        .HasDatabaseName("ix_payouts_state_made_at");

                    b.ToTable("payouts");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Payouts.PayoutPlace", b =>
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

                    b.Property<byte[]>("Content")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("content");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<string>("Ending")
                        .HasColumnType("text")
                        .HasColumnName("ending");

                    b.Property<string>("LastDigits")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("last_digits");

                    b.Property<byte[]>("NumberIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("number_index");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("UsableAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("usable_at");

                    b.Property<string>("Way")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("way");

                    b.HasKey("Id")
                        .HasName("pk_payout_places");

                    b.HasIndex("AccountId", "EndedAt")
                        .HasDatabaseName("ix_payout_places_account_id_ended_at");

                    b.ToTable("payout_places");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Refunds.Refund", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid?>("AskedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("asked_by");

                    b.Property<string>("Cause")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("cause");

                    b.Property<Guid?>("ChargeId")
                        .HasColumnType("uuid")
                        .HasColumnName("charge_id");

                    b.Property<DateTimeOffset?>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<Guid?>("DecidedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("decided_by");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<string>("From")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("from");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<DateTimeOffset>("MadeAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("made_at");

                    b.Property<Guid>("OrderId")
                        .HasColumnType("uuid")
                        .HasColumnName("order_id");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<Guid>("PersonId")
                        .HasColumnType("uuid")
                        .HasColumnName("person_id");

                    b.Property<string>("Reason")
                        .HasColumnType("text")
                        .HasColumnName("reason");

                    b.Property<string>("Route")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("route");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid?>("TryId")
                        .HasColumnType("uuid")
                        .HasColumnName("try_id");

                    b.HasKey("Id")
                        .HasName("pk_refunds");

                    b.HasIndex("ChargeId")
                        .HasDatabaseName("ix_refunds_charge_id");

                    b.HasIndex("OrderId")
                        .HasDatabaseName("ix_refunds_order_id");

                    b.HasIndex("PersonId", "MadeAt")
                        .HasDatabaseName("ix_refunds_person_id_made_at");

                    b.HasIndex("State", "MadeAt")
                        .HasDatabaseName("ix_refunds_state_made_at");

                    b.ToTable("refunds");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Transfers.Transfer", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("CompanyNumber")
                        .HasColumnType("text")
                        .HasColumnName("company_number");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<DateTimeOffset>("MadeAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("made_at");

                    b.Property<DateTimeOffset?>("NextAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("next_at");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<string>("PaysBack")
                        .HasColumnType("text")
                        .HasColumnName("pays_back");

                    b.Property<byte[]>("Receiver")
                        .HasColumnType("bytea")
                        .HasColumnName("receiver");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.Property<Guid>("SubjectId")
                        .HasColumnType("uuid")
                        .HasColumnName("subject_id");

                    b.Property<int>("Tries")
                        .HasColumnType("integer")
                        .HasColumnName("tries");

                    b.HasKey("Id")
                        .HasName("pk_transfers");

                    b.HasIndex("CompanyNumber")
                        .IsUnique()
                        .HasDatabaseName("ix_transfers_company_number");

                    b.HasIndex("NextAt")
                        .HasDatabaseName("ix_transfers_next_at");

                    b.HasIndex("Kind", "SubjectId")
                        .HasDatabaseName("ix_transfers_kind_subject_id");

                    b.ToTable("transfers");
                });

            modelBuilder.Entity("Platform.Payments.Infrastructure.Payouts.PayoutDay", b =>
                {
                    b.Property<DateOnly>("Day")
                        .HasColumnType("date")
                        .HasColumnName("day");

                    b.Property<DateTimeOffset>("RunAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("run_at");

                    b.HasKey("Day")
                        .HasName("pk_payout_days");

                    b.ToTable("payout_days");
                });

            modelBuilder.Entity("Platform.Payments.Infrastructure.Pretend.PretendPayment", b =>
                {
                    b.Property<Guid>("Number")
                        .HasColumnType("uuid")
                        .HasColumnName("number");

                    b.Property<string>("Answer")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("answer");

                    b.Property<DateTimeOffset?>("AnsweredAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("answered_at");

                    b.Property<long>("Asked")
                        .HasColumnType("bigint")
                        .HasColumnName("asked");

                    b.Property<string>("CardCode")
                        .HasColumnType("text")
                        .HasColumnName("card_code");

                    b.Property<string>("CompanyNumber")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("company_number");

                    b.Property<bool>("IsIn")
                        .HasColumnType("boolean")
                        .HasColumnName("is_in");

                    b.Property<bool>("KeepsCard")
                        .HasColumnType("boolean")
                        .HasColumnName("keeps_card");

                    b.Property<DateTimeOffset>("MadeAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("made_at");

                    b.Property<long>("Paisa")
                        .HasColumnType("bigint")
                        .HasColumnName("paisa");

                    b.Property<string>("Way")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("way");

                    b.HasKey("Number")
                        .HasName("pk_pretend_payments");

                    b.HasIndex("CompanyNumber")
                        .IsUnique()
                        .HasDatabaseName("ix_pretend_payments_company_number");

                    b.ToTable("pretend_payments");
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

            modelBuilder.Entity("Platform.Payments.Domain.Book.BookingLine", b =>
                {
                    b.HasOne("Platform.Payments.Domain.Book.Booking", null)
                        .WithMany("Lines")
                        .HasForeignKey("BookingId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_booking_lines_bookings_booking_id");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Charges.ChargeTry", b =>
                {
                    b.HasOne("Platform.Payments.Domain.Charges.Charge", null)
                        .WithMany()
                        .HasForeignKey("ChargeId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_charge_tries_charges_charge_id");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Earnings.PayerFine", b =>
                {
                    b.HasOne("Platform.Payments.Domain.Earnings.FinishedOrder", null)
                        .WithMany()
                        .HasForeignKey("OrderId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_payer_fines_finished_orders_order_id");
                });

            modelBuilder.Entity("Platform.Payments.Domain.Book.Booking", b =>
                {
                    b.Navigation("Lines");
                });
        }
    }
}
