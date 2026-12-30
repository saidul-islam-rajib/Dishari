using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Platform.Accounts.Infrastructure.Persistence;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(AccountsContext))]
    [Migration("20261230232247_RideNumbers")]
    partial class RideNumbers
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.16")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.Entity("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreApplication", b =>
                {
                    b.Property<string>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("text")
                        .HasColumnName("id");

                    b.Property<string>("ApplicationType")
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("application_type");

                    b.Property<string>("ClientId")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("client_id");

                    b.Property<string>("ClientSecret")
                        .HasColumnType("text")
                        .HasColumnName("client_secret");

                    b.Property<string>("ClientType")
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("client_type");

                    b.Property<string>("ConcurrencyToken")
                        .IsConcurrencyToken()
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("concurrency_token");

                    b.Property<string>("ConsentType")
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("consent_type");

                    b.Property<string>("DisplayName")
                        .HasColumnType("text")
                        .HasColumnName("display_name");

                    b.Property<string>("DisplayNames")
                        .HasColumnType("text")
                        .HasColumnName("display_names");

                    b.Property<string>("JsonWebKeySet")
                        .HasColumnType("text")
                        .HasColumnName("json_web_key_set");

                    b.Property<string>("Permissions")
                        .HasColumnType("text")
                        .HasColumnName("permissions");

                    b.Property<string>("PostLogoutRedirectUris")
                        .HasColumnType("text")
                        .HasColumnName("post_logout_redirect_uris");

                    b.Property<string>("Properties")
                        .HasColumnType("text")
                        .HasColumnName("properties");

                    b.Property<string>("RedirectUris")
                        .HasColumnType("text")
                        .HasColumnName("redirect_uris");

                    b.Property<string>("Requirements")
                        .HasColumnType("text")
                        .HasColumnName("requirements");

                    b.Property<string>("Settings")
                        .HasColumnType("text")
                        .HasColumnName("settings");

                    b.HasKey("Id")
                        .HasName("pk_open_iddict_applications");

                    b.HasIndex("ClientId")
                        .IsUnique()
                        .HasDatabaseName("ix_open_iddict_applications_client_id");

                    b.ToTable("open_iddict_applications", (string)null);
                });

            modelBuilder.Entity("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreAuthorization", b =>
                {
                    b.Property<string>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("text")
                        .HasColumnName("id");

                    b.Property<string>("ApplicationId")
                        .HasColumnType("text")
                        .HasColumnName("application_id");

                    b.Property<string>("ConcurrencyToken")
                        .IsConcurrencyToken()
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("concurrency_token");

                    b.Property<DateTime?>("CreationDate")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("creation_date");

                    b.Property<string>("Properties")
                        .HasColumnType("text")
                        .HasColumnName("properties");

                    b.Property<string>("Scopes")
                        .HasColumnType("text")
                        .HasColumnName("scopes");

                    b.Property<string>("Status")
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("status");

                    b.Property<string>("Subject")
                        .HasMaxLength(400)
                        .HasColumnType("character varying(400)")
                        .HasColumnName("subject");

                    b.Property<string>("Type")
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("type");

                    b.HasKey("Id")
                        .HasName("pk_open_iddict_authorizations");

                    b.HasIndex("ApplicationId", "Status", "Subject", "Type")
                        .HasDatabaseName("ix_open_iddict_authorizations_application_id_status_subject_ty~");

                    b.ToTable("open_iddict_authorizations", (string)null);
                });

            modelBuilder.Entity("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreScope", b =>
                {
                    b.Property<string>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("text")
                        .HasColumnName("id");

                    b.Property<string>("ConcurrencyToken")
                        .IsConcurrencyToken()
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("concurrency_token");

                    b.Property<string>("Description")
                        .HasColumnType("text")
                        .HasColumnName("description");

                    b.Property<string>("Descriptions")
                        .HasColumnType("text")
                        .HasColumnName("descriptions");

                    b.Property<string>("DisplayName")
                        .HasColumnType("text")
                        .HasColumnName("display_name");

                    b.Property<string>("DisplayNames")
                        .HasColumnType("text")
                        .HasColumnName("display_names");

                    b.Property<string>("Name")
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("name");

                    b.Property<string>("Properties")
                        .HasColumnType("text")
                        .HasColumnName("properties");

                    b.Property<string>("Resources")
                        .HasColumnType("text")
                        .HasColumnName("resources");

                    b.HasKey("Id")
                        .HasName("pk_open_iddict_scopes");

                    b.HasIndex("Name")
                        .IsUnique()
                        .HasDatabaseName("ix_open_iddict_scopes_name");

                    b.ToTable("open_iddict_scopes", (string)null);
                });

            modelBuilder.Entity("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreToken", b =>
                {
                    b.Property<string>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("text")
                        .HasColumnName("id");

                    b.Property<string>("ApplicationId")
                        .HasColumnType("text")
                        .HasColumnName("application_id");

                    b.Property<string>("AuthorizationId")
                        .HasColumnType("text")
                        .HasColumnName("authorization_id");

                    b.Property<string>("ConcurrencyToken")
                        .IsConcurrencyToken()
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("concurrency_token");

                    b.Property<DateTime?>("CreationDate")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("creation_date");

                    b.Property<DateTime?>("ExpirationDate")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("expiration_date");

                    b.Property<string>("Payload")
                        .HasColumnType("text")
                        .HasColumnName("payload");

                    b.Property<string>("Properties")
                        .HasColumnType("text")
                        .HasColumnName("properties");

                    b.Property<DateTime?>("RedemptionDate")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("redemption_date");

                    b.Property<string>("ReferenceId")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("reference_id");

                    b.Property<string>("Status")
                        .HasMaxLength(50)
                        .HasColumnType("character varying(50)")
                        .HasColumnName("status");

                    b.Property<string>("Subject")
                        .HasMaxLength(400)
                        .HasColumnType("character varying(400)")
                        .HasColumnName("subject");

                    b.Property<string>("Type")
                        .HasMaxLength(150)
                        .HasColumnType("character varying(150)")
                        .HasColumnName("type");

                    b.HasKey("Id")
                        .HasName("pk_open_iddict_tokens");

                    b.HasIndex("AuthorizationId")
                        .HasDatabaseName("ix_open_iddict_tokens_authorization_id");

                    b.HasIndex("ReferenceId")
                        .IsUnique()
                        .HasDatabaseName("ix_open_iddict_tokens_reference_id");

                    b.HasIndex("ApplicationId", "Status", "Subject", "Type")
                        .HasDatabaseName("ix_open_iddict_tokens_application_id_status_subject_type");

                    b.ToTable("open_iddict_tokens", (string)null);
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Accounts.Account", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<byte[]>("EmailContent")
                        .HasColumnType("bytea")
                        .HasColumnName("email_content");

                    b.Property<byte[]>("EmailIndex")
                        .HasColumnType("bytea")
                        .HasColumnName("email_index");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("name");

                    b.Property<byte[]>("NumberContent")
                        .HasColumnType("bytea")
                        .HasColumnName("number_content");

                    b.Property<byte[]>("NumberIndex")
                        .HasColumnType("bytea")
                        .HasColumnName("number_index");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<bool>("ShowsNumber")
                        .HasColumnType("boolean")
                        .HasColumnName("shows_number");

                    b.HasKey("Id")
                        .HasName("pk_accounts");

                    b.HasIndex("EmailIndex")
                        .IsUnique()
                        .HasDatabaseName("ix_accounts_email_index");

                    b.HasIndex("NumberIndex")
                        .IsUnique()
                        .HasDatabaseName("ix_accounts_number_index");

                    b.ToTable("accounts");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Accounts.BlockedContact", b =>
                {
                    b.Property<byte[]>("ContactIndex")
                        .HasColumnType("bytea")
                        .HasColumnName("contact_index");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.HasKey("ContactIndex")
                        .HasName("pk_blocked_contacts");

                    b.HasIndex("AccountId")
                        .HasDatabaseName("ix_blocked_contacts_account_id");

                    b.ToTable("blocked_contacts");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Ages.AccountAge", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("AdultAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("adult_at");

                    b.Property<DateTimeOffset?>("GuardianAgreedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("guardian_agreed_at");

                    b.Property<byte[]>("GuardianContent")
                        .HasColumnType("bytea")
                        .HasColumnName("guardian_content");

                    b.Property<byte[]>("GuardianIndex")
                        .HasColumnType("bytea")
                        .HasColumnName("guardian_index");

                    b.Property<bool>("HasNumber")
                        .HasColumnType("boolean")
                        .HasColumnName("has_number");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("StatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("stated_at");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_account_ages");

                    b.HasIndex("AdultAt")
                        .HasDatabaseName("ix_account_ages_adult_at");

                    b.HasIndex("GuardianIndex")
                        .HasDatabaseName("ix_account_ages_guardian_index");

                    b.ToTable("account_ages");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Agreements.AgreementAnswer", b =>
                {
                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<Guid>("AnswerId")
                        .HasColumnType("uuid")
                        .HasColumnName("answer_id");

                    b.Property<bool>("Accepted")
                        .HasColumnType("boolean")
                        .HasColumnName("accepted");

                    b.Property<DateTimeOffset>("AnsweredAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("answered_at");

                    b.Property<string>("Key")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("key");

                    b.Property<string>("Language")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("language");

                    b.Property<DateTimeOffset>("ReceivedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("received_at");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("AccountId", "AnswerId")
                        .HasName("pk_agreement_answers");

                    b.ToTable("agreement_answers");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Codes.CodeRequest", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Channel")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("channel");

                    b.Property<byte[]>("CodeContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("code_content");

                    b.Property<byte[]>("ContactContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("contact_content");

                    b.Property<byte[]>("ContactIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("contact_index");

                    b.Property<DateTimeOffset>("ExpiresAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("expires_at");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<string>("Language")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("language");

                    b.Property<Guid>("PhoneId")
                        .HasColumnType("uuid")
                        .HasColumnName("phone_id");

                    b.Property<string>("Purpose")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("purpose");

                    b.Property<DateTimeOffset>("RequestedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("requested_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.Property<int>("TimesSent")
                        .HasColumnType("integer")
                        .HasColumnName("times_sent");

                    b.Property<int>("TriesLeft")
                        .HasColumnType("integer")
                        .HasColumnName("tries_left");

                    b.Property<DateTimeOffset?>("UsedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("used_at");

                    b.HasKey("Id")
                        .HasName("pk_code_requests");

                    b.HasIndex("SentAt")
                        .HasDatabaseName("ix_code_requests_sent_at");

                    b.HasIndex("ContactIndex", "RequestedAt")
                        .HasDatabaseName("ix_code_requests_contact_index_requested_at");

                    b.HasIndex("PhoneId", "RequestedAt")
                        .HasDatabaseName("ix_code_requests_phone_id_requested_at");

                    b.ToTable("code_requests");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Memberships.Membership", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset>("AskedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("asked_at");

                    b.Property<DateTimeOffset?>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<string>("Reason")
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

                    b.Property<string>("Type")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("type");

                    b.HasKey("Id")
                        .HasName("pk_memberships");

                    b.HasIndex("AskedAt")
                        .HasDatabaseName("ix_memberships_asked_at")
                        .HasFilter("state = 'Asked'");

                    b.HasIndex("AccountId", "Type")
                        .IsUnique()
                        .HasDatabaseName("ix_memberships_account_id_type");

                    b.ToTable("memberships");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Messages.SentMessage", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Channel")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("channel");

                    b.Property<byte[]>("ContactIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("contact_index");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("kind");

                    b.Property<DateTimeOffset>("SentAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("sent_at");

                    b.HasKey("Id")
                        .HasName("pk_sent_messages");

                    b.HasIndex("SentAt")
                        .HasDatabaseName("ix_sent_messages_sent_at");

                    b.HasIndex("ContactIndex", "SentAt")
                        .HasDatabaseName("ix_sent_messages_contact_index_sent_at");

                    b.ToTable("sent_messages");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Phones.Phone", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("AppVersion")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("app_version");

                    b.Property<DateTimeOffset>("FirstSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("first_seen_at");

                    b.Property<Guid>("InstallId")
                        .HasColumnType("uuid")
                        .HasColumnName("install_id");

                    b.Property<DateTimeOffset>("LastSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_seen_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<byte[]>("SecretHash")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("secret_hash");

                    b.Property<string>("System")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("system");

                    b.HasKey("Id")
                        .HasName("pk_phones");

                    b.HasIndex("InstallId")
                        .IsUnique()
                        .HasDatabaseName("ix_phones_install_id");

                    b.ToTable("phones");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.QuickKeys.QuickKey", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<DateTimeOffset?>("LastUsedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_used_at");

                    b.Property<Guid>("PhoneId")
                        .HasColumnType("uuid")
                        .HasColumnName("phone_id");

                    b.Property<byte[]>("PublicKey")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("public_key");

                    b.Property<byte[]>("Question")
                        .HasColumnType("bytea")
                        .HasColumnName("question");

                    b.Property<DateTimeOffset?>("QuestionEndsAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("question_ends_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_quick_keys");

                    b.HasIndex("AccountId")
                        .HasDatabaseName("ix_quick_keys_account_id");

                    b.HasIndex("PhoneId")
                        .HasDatabaseName("ix_quick_keys_phone_id");

                    b.ToTable("quick_keys");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Recoveries.Recovery", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid?>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<bool?>("Approved")
                        .HasColumnType("boolean")
                        .HasColumnName("approved");

                    b.Property<DateTimeOffset>("DecidableFrom")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decidable_from");

                    b.Property<DateTimeOffset?>("DecidedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("decided_at");

                    b.Property<DateTimeOffset>("ExpiresAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("expires_at");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("name");

                    b.Property<byte[]>("NewNumberContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("new_number_content");

                    b.Property<byte[]>("NewNumberIndex")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("new_number_index");

                    b.Property<string>("Note")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("note");

                    b.Property<DateTimeOffset?>("ObjectedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("objected_at");

                    b.Property<byte[]>("OldNumberContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("old_number_content");

                    b.Property<Guid>("PhoneId")
                        .HasColumnType("uuid")
                        .HasColumnName("phone_id");

                    b.Property<DateTimeOffset>("RequestedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("requested_at");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.HasKey("Id")
                        .HasName("pk_recoveries");

                    b.HasIndex("AccountId")
                        .HasDatabaseName("ix_recoveries_account_id");

                    b.HasIndex("PhoneId")
                        .HasDatabaseName("ix_recoveries_phone_id");

                    b.HasIndex("RequestedAt")
                        .HasDatabaseName("ix_recoveries_requested_at");

                    b.ToTable("recoveries");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.RideNumbers.RideMeeting", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("BeganAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("began_at");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<Guid>("CustomerId")
                        .HasColumnType("uuid")
                        .HasColumnName("customer_id");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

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

                    b.HasKey("Id")
                        .HasName("pk_ride_meetings");

                    b.HasIndex("ChangedAt")
                        .HasDatabaseName("ix_ride_meetings_changed_at");

                    b.HasIndex("TripId", "RiderId")
                        .IsUnique()
                        .HasDatabaseName("ix_ride_meetings_trip_id_rider_id");

                    b.ToTable("ride_meetings");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Roles.Role", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<bool>("IsOwner")
                        .HasColumnType("boolean")
                        .HasColumnName("is_owner");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(60)
                        .HasColumnType("character varying(60)")
                        .HasColumnName("name");

                    b.Property<string>("NameKey")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name_key");

                    b.Property<int>("People")
                        .HasColumnType("integer")
                        .HasColumnName("people");

                    b.PrimitiveCollection<string[]>("Permissions")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("permissions");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_roles");

                    b.HasIndex("IsOwner")
                        .IsUnique()
                        .HasDatabaseName("ix_roles_is_owner")
                        .HasFilter("is_owner");

                    b.HasIndex("NameKey")
                        .IsUnique()
                        .HasDatabaseName("ix_roles_name_key");

                    b.ToTable("roles");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Roles.RoleGrant", b =>
                {
                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<Guid>("RoleId")
                        .HasColumnType("uuid")
                        .HasColumnName("role_id");

                    b.Property<DateTimeOffset>("GivenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("given_at");

                    b.HasKey("AccountId", "RoleId")
                        .HasName("pk_role_grants");

                    b.HasIndex("RoleId")
                        .HasDatabaseName("ix_role_grants_role_id");

                    b.ToTable("role_grants");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.SecondLocks.SecondLock", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<byte[]>("BackupContent")
                        .HasColumnType("bytea")
                        .HasColumnName("backup_content");

                    b.Property<byte[]>("BackupIndex")
                        .HasColumnType("bytea")
                        .HasColumnName("backup_index");

                    b.Property<int>("FailedTries")
                        .HasColumnType("integer")
                        .HasColumnName("failed_tries");

                    b.Property<byte[]>("KeyContent")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("key_content");

                    b.Property<long>("LastCodeStep")
                        .HasColumnType("bigint")
                        .HasColumnName("last_code_step");

                    b.Property<DateTimeOffset?>("PausedUntil")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("paused_until");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.PrimitiveCollection<string[]>("SpareCodeHashes")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("spare_code_hashes");

                    b.Property<DateTimeOffset?>("TurnedOnAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("turned_on_at");

                    b.HasKey("Id")
                        .HasName("pk_second_locks");

                    b.HasIndex("AccountId")
                        .IsUnique()
                        .HasDatabaseName("ix_second_locks_account_id");

                    b.ToTable("second_locks");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Sessions.Session", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<string>("ActingAs")
                        .HasColumnType("text")
                        .HasColumnName("acting_as");

                    b.Property<DateTimeOffset?>("EndedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("ended_at");

                    b.Property<string>("EndedBy")
                        .HasColumnType("text")
                        .HasColumnName("ended_by");

                    b.Property<DateTimeOffset>("LastUsedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_used_at");

                    b.Property<Guid?>("PhoneId")
                        .HasColumnType("uuid")
                        .HasColumnName("phone_id");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<DateTimeOffset>("StartedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("started_at");

                    b.Property<bool>("TwoSteps")
                        .HasColumnType("boolean")
                        .HasColumnName("two_steps");

                    b.HasKey("Id")
                        .HasName("pk_sessions");

                    b.HasIndex("AccountId")
                        .HasDatabaseName("ix_sessions_account_id");

                    b.HasIndex("PhoneId")
                        .IsUnique()
                        .HasDatabaseName("ix_sessions_phone_id")
                        .HasFilter("ended_at is null");

                    b.ToTable("sessions");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Settings.Setting", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Audience")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("audience");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<string>("DefaultValue")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("default_value");

                    b.Property<string>("Key")
                        .IsRequired()
                        .HasMaxLength(120)
                        .HasColumnType("character varying(120)")
                        .HasColumnName("key");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<string>("Rules")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("rules");

                    b.Property<string>("Service")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("service");

                    b.Property<string>("Texts")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("texts");

                    b.Property<string>("Value")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("value");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_settings");

                    b.HasIndex("Key")
                        .IsUnique()
                        .HasDatabaseName("ix_settings_key");

                    b.ToTable("settings");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Settings.SettingChange", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("ChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("changed_at");

                    b.Property<Guid?>("ChangedBy")
                        .HasColumnType("uuid")
                        .HasColumnName("changed_by");

                    b.Property<string>("Reason")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("reason");

                    b.Property<Guid>("SettingId")
                        .HasColumnType("uuid")
                        .HasColumnName("setting_id");

                    b.Property<int?>("Undoes")
                        .HasColumnType("integer")
                        .HasColumnName("undoes");

                    b.Property<string>("Value")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("value");

                    b.Property<int>("Version")
                        .HasColumnType("integer")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_setting_changes");

                    b.HasIndex("SettingId", "Version")
                        .IsUnique()
                        .HasDatabaseName("ix_setting_changes_setting_id_version");

                    b.ToTable("setting_changes");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Staff.StaffMember", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AccountId")
                        .HasColumnType("uuid")
                        .HasColumnName("account_id");

                    b.Property<int>("FailedTries")
                        .HasColumnType("integer")
                        .HasColumnName("failed_tries");

                    b.Property<DateTimeOffset?>("InvitationEndsAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("invitation_ends_at");

                    b.Property<byte[]>("InvitationHash")
                        .HasColumnType("bytea")
                        .HasColumnName("invitation_hash");

                    b.Property<DateTimeOffset>("JoinedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("joined_at");

                    b.Property<long>("LastCodeStep")
                        .HasColumnType("bigint")
                        .HasColumnName("last_code_step");

                    b.Property<DateTimeOffset?>("LastSignedInAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_signed_in_at");

                    b.Property<DateTimeOffset?>("LockedUntil")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("locked_until");

                    b.Property<string>("PasswordHash")
                        .HasColumnType("text")
                        .HasColumnName("password_hash");

                    b.Property<uint>("RowVersion")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAddOrUpdate()
                        .HasColumnType("xid")
                        .HasColumnName("xmin");

                    b.Property<byte[]>("SecondStepSecret")
                        .IsRequired()
                        .HasColumnType("bytea")
                        .HasColumnName("second_step_secret");

                    b.PrimitiveCollection<string[]>("SpareCodeHashes")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("spare_code_hashes");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("state");

                    b.HasKey("Id")
                        .HasName("pk_staff");

                    b.HasIndex("AccountId")
                        .IsUnique()
                        .HasDatabaseName("ix_staff_account_id");

                    b.HasIndex("InvitationHash")
                        .IsUnique()
                        .HasDatabaseName("ix_staff_invitation_hash");

                    b.HasIndex("JoinedAt")
                        .HasDatabaseName("ix_staff_joined_at");

                    b.ToTable("staff");
                });

            modelBuilder.Entity("Platform.Accounts.Infrastructure.Access.DeclaredPermission", b =>
                {
                    b.Property<string>("Service")
                        .HasColumnType("text")
                        .HasColumnName("service");

                    b.Property<string>("Name")
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.HasKey("Service", "Name")
                        .HasName("pk_declared_permissions");

                    b.ToTable("declared_permissions", (string)null);
                });

            modelBuilder.Entity("Platform.Accounts.Infrastructure.Access.RightsStamp", b =>
                {
                    b.Property<int>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("integer")
                        .HasColumnName("id");

                    NpgsqlPropertyBuilderExtensions.UseIdentityByDefaultColumn(b.Property<int>("Id"));

                    b.Property<long>("Version")
                        .HasColumnType("bigint")
                        .HasColumnName("version");

                    b.HasKey("Id")
                        .HasName("pk_rights_stamps");

                    b.ToTable("rights_stamps");
                });

            modelBuilder.Entity("Platform.Application.AuditRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Action")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("action");

                    b.Property<DateTimeOffset>("At")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("at");

                    b.Property<Guid>("By")
                        .HasColumnType("uuid")
                        .HasColumnName("by");

                    b.PrimitiveCollection<string[]>("Failures")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("failures");

                    b.Property<string>("Reason")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("reason");

                    b.Property<string>("Target")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("target");

                    b.HasKey("Id")
                        .HasName("pk_audit_records");

                    b.HasIndex("By", "Id")
                        .HasDatabaseName("ix_audit_records_by_id");

                    b.HasIndex("Target", "Id")
                        .HasDatabaseName("ix_audit_records_target_id");

                    b.ToTable("audit_records");
                });

            modelBuilder.Entity("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreAuthorization", b =>
                {
                    b.HasOne("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreApplication", "Application")
                        .WithMany("Authorizations")
                        .HasForeignKey("ApplicationId")
                        .HasConstraintName("fk_open_iddict_authorizations_open_iddict_applications_applica~");

                    b.Navigation("Application");
                });

            modelBuilder.Entity("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreToken", b =>
                {
                    b.HasOne("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreApplication", "Application")
                        .WithMany("Tokens")
                        .HasForeignKey("ApplicationId")
                        .HasConstraintName("fk_open_iddict_tokens_open_iddict_applications_application_id");

                    b.HasOne("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreAuthorization", "Authorization")
                        .WithMany("Tokens")
                        .HasForeignKey("AuthorizationId")
                        .HasConstraintName("fk_open_iddict_tokens_open_iddict_authorizations_authorization~");

                    b.Navigation("Application");

                    b.Navigation("Authorization");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Ages.AccountAge", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Accounts.Account", null)
                        .WithOne()
                        .HasForeignKey("Platform.Accounts.Domain.Ages.AccountAge", "Id")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_account_ages_accounts_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Agreements.AgreementAnswer", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Accounts.Account", null)
                        .WithMany()
                        .HasForeignKey("AccountId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_agreement_answers_accounts_account_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Codes.CodeRequest", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Phones.Phone", null)
                        .WithMany()
                        .HasForeignKey("PhoneId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_code_requests_phones_phone_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Memberships.Membership", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Accounts.Account", null)
                        .WithMany()
                        .HasForeignKey("AccountId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_memberships_accounts_account_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.QuickKeys.QuickKey", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Accounts.Account", null)
                        .WithMany()
                        .HasForeignKey("AccountId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_quick_keys_accounts_account_id");

                    b.HasOne("Platform.Accounts.Domain.Phones.Phone", null)
                        .WithMany()
                        .HasForeignKey("PhoneId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_quick_keys_phones_phone_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Recoveries.Recovery", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Accounts.Account", null)
                        .WithMany()
                        .HasForeignKey("AccountId")
                        .HasConstraintName("fk_recoveries_accounts_account_id");

                    b.HasOne("Platform.Accounts.Domain.Phones.Phone", null)
                        .WithMany()
                        .HasForeignKey("PhoneId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_recoveries_phones_phone_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Roles.RoleGrant", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Accounts.Account", null)
                        .WithMany()
                        .HasForeignKey("AccountId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_role_grants_accounts_account_id");

                    b.HasOne("Platform.Accounts.Domain.Roles.Role", null)
                        .WithMany()
                        .HasForeignKey("RoleId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_role_grants_roles_role_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.SecondLocks.SecondLock", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Accounts.Account", null)
                        .WithMany()
                        .HasForeignKey("AccountId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_second_locks_accounts_account_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Sessions.Session", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Accounts.Account", null)
                        .WithMany()
                        .HasForeignKey("AccountId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_sessions_accounts_account_id");

                    b.HasOne("Platform.Accounts.Domain.Phones.Phone", null)
                        .WithMany()
                        .HasForeignKey("PhoneId")
                        .HasConstraintName("fk_sessions_phones_phone_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Settings.SettingChange", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Settings.Setting", null)
                        .WithMany()
                        .HasForeignKey("SettingId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_setting_changes_settings_setting_id");
                });

            modelBuilder.Entity("Platform.Accounts.Domain.Staff.StaffMember", b =>
                {
                    b.HasOne("Platform.Accounts.Domain.Accounts.Account", null)
                        .WithMany()
                        .HasForeignKey("AccountId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_staff_accounts_account_id");
                });

            modelBuilder.Entity("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreApplication", b =>
                {
                    b.Navigation("Authorizations");

                    b.Navigation("Tokens");
                });

            modelBuilder.Entity("OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreAuthorization", b =>
                {
                    b.Navigation("Tokens");
                });
        }
    }
}
