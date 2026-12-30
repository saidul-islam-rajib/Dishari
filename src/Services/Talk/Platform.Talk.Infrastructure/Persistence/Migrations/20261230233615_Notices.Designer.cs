using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Talk.Infrastructure.Persistence;


namespace Platform.Talk.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(TalkContext))]
    [Migration("20261230233615_Notices")]
    partial class Notices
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

            modelBuilder.Entity("Platform.Talk.Domain.Calls.Call", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("AnsweredAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("answered_at");

                    b.Property<Guid>("By")
                        .HasColumnType("uuid")
                        .HasColumnName("by");

                    b.Property<DateTimeOffset?>("CallerSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("caller_seen_at");

                    b.Property<Guid>("ChatId")
                        .HasColumnType("uuid")
                        .HasColumnName("chat_id");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<int>("Number")
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.Property<DateTimeOffset?>("OtherSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("other_seen_at");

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

                    b.Property<Guid>("To")
                        .HasColumnType("uuid")
                        .HasColumnName("to");

                    b.HasKey("Id")
                        .HasName("pk_calls");

                    b.HasIndex("By")
                        .HasDatabaseName("ix_calls_by");

                    b.HasIndex("StartedAt")
                        .HasDatabaseName("ix_calls_started_at")
                        .HasFilter("ended_at is null");

                    b.HasIndex("ChatId", "Number")
                        .IsUnique()
                        .HasDatabaseName("ix_calls_chat_id_number");

                    b.ToTable("calls");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Chats.Chat", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid?>("ActiveSubjectId")
                        .HasColumnType("uuid")
                        .HasColumnName("active_subject_id");

                    b.Property<string>("Customer")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("customer");

                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid")
                        .HasColumnName("customer_id");

                    b.Property<DateTimeOffset>("LastAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_at");

                    b.Property<int>("LastNumber")
                        .HasColumnType("integer")
                        .HasColumnName("last_number");

                    b.Property<DateTimeOffset>("OpenedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("opened_at");

                    b.Property<DateTimeOffset?>("RideEndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ride_ended_at");

                    b.Property<string>("Rider")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("rider");

                    b.Property<Guid>("RiderId")
                        .HasColumnType("uuid")
                        .HasColumnName("rider_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.Property<int>("Waiting")
                        .HasColumnType("integer")
                        .HasColumnName("waiting");

                    b.Property<Guid?>("WaitingBy")
                        .HasColumnType("uuid")
                        .HasColumnName("waiting_by");

                    b.HasKey("Id")
                        .HasName("pk_chats");

                    b.HasIndex("CustomerId", "LastAt")
                        .HasDatabaseName("ix_chats_customer_id_last_at");

                    b.HasIndex("CustomerId", "RiderId")
                        .IsUnique()
                        .HasDatabaseName("ix_chats_customer_id_rider_id");

                    b.HasIndex("RiderId", "LastAt")
                        .HasDatabaseName("ix_chats_rider_id_last_at");

                    b.ToTable("chats");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Chats.ChatMessage", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("By")
                        .HasColumnType("uuid")
                        .HasColumnName("by");

                    b.Property<Guid>("ChatId")
                        .HasColumnType("uuid")
                        .HasColumnName("chat_id");

                    b.Property<bool>("IsCall")
                        .HasColumnType("boolean")
                        .HasColumnName("is_call");

                    b.Property<int>("Number")
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.Property<string>("Quick")
                        .HasColumnType("text")
                        .HasColumnName("quick");

                    b.Property<DateTimeOffset>("ReceivedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("received_at");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<Guid?>("SubjectId")
                        .HasColumnType("uuid")
                        .HasColumnName("subject_id");

                    b.Property<byte[]>("TextContent")
                        .HasColumnType("bytea")
                        .HasColumnName("text_content");

                    b.HasKey("Id")
                        .HasName("pk_chat_messages");

                    b.HasIndex("By", "ReceivedAt")
                        .HasDatabaseName("ix_chat_messages_by_received_at");

                    b.HasIndex("ChatId", "Number")
                        .IsUnique()
                        .HasDatabaseName("ix_chat_messages_chat_id_number");

                    b.ToTable("chat_messages");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Chats.ChatSubject", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("BeganAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("began_at");

                    b.Property<Guid>("ChatId")
                        .HasColumnType("uuid")
                        .HasColumnName("chat_id");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<Guid>("SubjectId")
                        .HasColumnType("uuid")
                        .HasColumnName("subject_id");

                    b.HasKey("Id")
                        .HasName("pk_chat_subjects");

                    b.HasIndex("ChatId")
                        .HasDatabaseName("ix_chat_subjects_chat_id");

                    b.HasIndex("SubjectId", "ChatId")
                        .IsUnique()
                        .HasDatabaseName("ix_chat_subjects_subject_id_chat_id");

                    b.ToTable("chat_subjects");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Chats.ChatWish", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<bool>("StopsAll")
                        .HasColumnType("boolean")
                        .HasColumnName("stops_all");

                    b.HasKey("Id")
                        .HasName("pk_chat_wishes");

                    b.ToTable("chat_wishes");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Notices.LockScreen", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<byte[]>("AddressContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("address_content");

                    b.Property<DateTimeOffset?>("ArrivesAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("arrives_at");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<bool>("IsWaiting")
                        .HasColumnType("boolean")
                        .HasColumnName("is_waiting");

                    b.Property<Guid>("RideId")
                        .HasColumnType("uuid")
                        .HasColumnName("ride_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Step")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("step");

                    b.Property<string>("System")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("system");

                    b.HasKey("Id")
                        .HasName("pk_lock_screens");

                    b.HasIndex("ChangedAt")
                        .HasDatabaseName("ix_lock_screens_changed_at")
                        .HasFilter("is_waiting");

                    b.HasIndex("RideId", "AccountId")
                        .IsUnique()
                        .HasDatabaseName("ix_lock_screens_ride_id_account_id");

                    b.ToTable("lock_screens");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Notices.News", b =>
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

                    b.Property<string>("Group")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("group");

                    b.Property<bool>("IsPushed")
                        .HasColumnType("boolean")
                        .HasColumnName("is_pushed");

                    b.Property<Guid?>("PushedUpTo")
                        .HasColumnType("uuid")
                        .HasColumnName("pushed_up_to");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset?>("StoppedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("stopped_at");

                    b.Property<string>("Texts")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("texts");

                    b.Property<DateTimeOffset>("Until")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("until");

                    b.HasKey("Id")
                        .HasName("pk_news");

                    b.HasIndex("Until")
                        .HasDatabaseName("ix_news_until");

                    b.ToTable("news");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Notices.Notice", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset>("DueAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("due_at");

                    b.Property<string>("Group")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("group");

                    b.Property<bool>("IsOnlyPushed")
                        .HasColumnType("boolean")
                        .HasColumnName("is_only_pushed");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<string>("Push")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("push");

                    b.Property<DateTimeOffset?>("ReadAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("read_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<Guid>("SubjectId")
                        .HasColumnType("uuid")
                        .HasColumnName("subject_id");

                    b.HasKey("Id")
                        .HasName("pk_notices");

                    b.HasIndex("DueAt")
                        .HasDatabaseName("ix_notices_due_at")
                        .HasFilter("push = 'Waiting'");

                    b.HasIndex("AccountId", "DueAt")
                        .HasDatabaseName("ix_notices_account_id_due_at");

                    b.ToTable("notices");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Notices.NoticeWish", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<bool>("WantsLockScreen")
                        .HasColumnType("boolean")
                        .HasColumnName("wants_lock_screen");

                    b.Property<bool>("WantsOffers")
                        .HasColumnType("boolean")
                        .HasColumnName("wants_offers");

                    b.HasKey("Id")
                        .HasName("pk_notice_wishes");

                    b.ToTable("notice_wishes");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Notices.PushPhone", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<byte[]>("AddressContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("address_content");

                    b.Property<byte[]>("AddressIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("address_index");

                    b.Property<string>("Language")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("language");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("seen_at");

                    b.Property<string>("System")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("system");

                    b.HasKey("Id")
                        .HasName("pk_push_phones");

                    b.HasIndex("AccountId")
                        .HasDatabaseName("ix_push_phones_account_id");

                    b.HasIndex("AddressIndex")
                        .IsUnique()
                        .HasDatabaseName("ix_push_phones_address_index");

                    b.ToTable("push_phones");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Notices.SeenNews", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<Guid>("NewsId")
                        .HasColumnType("uuid")
                        .HasColumnName("news_id");

                    b.HasKey("Id")
                        .HasName("pk_seen_news");

                    b.HasIndex("NewsId")
                        .HasDatabaseName("ix_seen_news_news_id");

                    b.HasIndex("AccountId", "NewsId")
                        .IsUnique()
                        .HasDatabaseName("ix_seen_news_account_id_news_id");

                    b.ToTable("seen_news");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Calls.Call", b =>
                {
                    b.HasOne("Platform.Talk.Domain.Chats.Chat", null)
                        .WithMany()
                        .HasForeignKey("ChatId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_calls_chats_chat_id");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Chats.ChatMessage", b =>
                {
                    b.HasOne("Platform.Talk.Domain.Chats.Chat", null)
                        .WithMany()
                        .HasForeignKey("ChatId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_chat_messages_chats_chat_id");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Chats.ChatSubject", b =>
                {
                    b.HasOne("Platform.Talk.Domain.Chats.Chat", null)
                        .WithMany()
                        .HasForeignKey("ChatId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_chat_subjects_chats_chat_id");
                });

            modelBuilder.Entity("Platform.Talk.Domain.Notices.SeenNews", b =>
                {
                    b.HasOne("Platform.Talk.Domain.Notices.News", null)
                        .WithMany()
                        .HasForeignKey("NewsId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_seen_news_news_news_id");
                });
        }
    }
}
