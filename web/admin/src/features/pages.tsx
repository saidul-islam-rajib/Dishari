import type { ReactNode } from "react";
import { AuditPage } from "@/features/audit/AuditPage.tsx";
import { FilmsPage } from "@/features/films/FilmsPage.tsx";
import { HoleMapPage } from "@/features/map/HoleMapPage.tsx";
import { RechecksPage } from "@/features/map/RechecksPage.tsx";
import { RidesPage } from "@/features/map/RidesPage.tsx";
import { WarningsPage } from "@/features/map/WarningsPage.tsx";
import { DisagreementsPage } from "@/features/marking/DisagreementsPage.tsx";
import { GuidePage } from "@/features/marking/GuidePage.tsx";
import { MarkingPage } from "@/features/marking/MarkingPage.tsx";
import { ModelsPage } from "@/features/models/ModelsPage.tsx";
import { SetsPage } from "@/features/models/SetsPage.tsx";
import { BankPage } from "@/features/money/BankPage.tsx";
import { CompanyPage } from "@/features/money/CompanyPage.tsx";
import { MoneyPage } from "@/features/money/MoneyPage.tsx";
import { PaymentsPage } from "@/features/money/PaymentsPage.tsx";
import { PayoutsPage } from "@/features/money/PayoutsPage.tsx";
import { RefundsPage } from "@/features/money/RefundsPage.tsx";
import { NumbersPage } from "@/features/numbers/NumbersPage.tsx";
import { OfficesPage } from "@/features/offices/OfficesPage.tsx";
import { VisitsPage } from "@/features/offices/VisitsPage.tsx";
import { PaperRulesPage } from "@/features/papers/PaperRulesPage.tsx";
import { PapersPage } from "@/features/papers/PapersPage.tsx";
import { RiderAccountsPage } from "@/features/papers/RiderAccountsPage.tsx";
import { WorkPhotosPage } from "@/features/papers/WorkPhotosPage.tsx";
import { MembershipsPage } from "@/features/requests/MembershipsPage.tsx";
import { RecoveriesPage } from "@/features/requests/RecoveriesPage.tsx";
import { ReviewsPage } from "@/features/reviews/ReviewsPage.tsx";
import { DoubtedPage } from "@/features/riders/DoubtedPage.tsx";
import { RidersPage } from "@/features/riders/RidersPage.tsx";
import { SuddenPlacesPage } from "@/features/riders/SuddenPlacesPage.tsx";
import { RolesPage } from "@/features/roles/RolesPage.tsx";
import { ServicesPage } from "@/features/services/ServicesPage.tsx";
import { SettingsPage } from "@/features/settings/SettingsPage.tsx";
import { SignUpPage } from "@/features/sign-up/SignUpPage.tsx";
import { StaffPage } from "@/features/staff/StaffPage.tsx";
import { TicketsPage } from "@/features/tickets/TicketsPage.tsx";
import type { Permission } from "@/shared/permissions.ts";
import type { TextKey } from "@/shared/texts.ts";
import type { IconName } from "@/shared/ui/icons.ts";
import { AlertsPage } from "./alerts/AlertsPage.tsx";
import { CorrectionsPage } from "./corrections/CorrectionsPage.tsx";
import { LettersPage } from "./letters/LettersPage.tsx";
import { LandmarksPage } from "./roads/LandmarksPage.tsx";
import { RoadsPage } from "./roads/RoadsPage.tsx";

export const menuGroups = ["road", "model", "help", "people", "money", "team", "system"] as const;

export type MenuGroup = (typeof menuGroups)[number];

export interface MenuPage {
  path: string;
  group: MenuGroup;
  icon: IconName;
  title: TextKey;
  help: TextKey;
  permission: Permission;
  content: ReactNode;
}

export const menuPages: MenuPage[] = [
  {
    path: "/map",
    group: "road",
    icon: "map",
    title: "dashboard.map",
    help: "dashboard.map_help",
    permission: "dangers.view",
    content: <HoleMapPage />,
  },
  {
    path: "/reviews",
    group: "road",
    icon: "list-checks",
    title: "dashboard.reviews",
    help: "dashboard.reviews_help",
    permission: "reports.review",
    content: <ReviewsPage />,
  },
  {
    path: "/doubted",
    group: "people",
    icon: "thumbs-down",
    title: "dashboard.doubted",
    help: "dashboard.doubted_help",
    permission: "reports.review",
    content: <DoubtedPage />,
  },
  {
    path: "/sudden-places",
    group: "road",
    icon: "octagon-alert",
    title: "dashboard.sudden",
    help: "dashboard.sudden_help",
    permission: "reports.review",
    content: <SuddenPlacesPage />,
  },
  {
    path: "/riders",
    group: "people",
    icon: "users",
    title: "dashboard.riders",
    help: "dashboard.riders_help",
    permission: "riders.manage",
    content: <RidersPage />,
  },
  {
    path: "/papers",
    group: "people",
    icon: "id-card",
    title: "dashboard.papers",
    help: "dashboard.papers_help",
    permission: "papers.check",
    content: <PapersPage />,
  },
  {
    path: "/work-photos",
    group: "people",
    icon: "hard-hat",
    title: "dashboard.work_photos",
    help: "dashboard.work_photos_help",
    permission: "papers.check",
    content: <WorkPhotosPage />,
  },
  {
    path: "/rider-accounts",
    group: "people",
    icon: "badge-check",
    title: "dashboard.rider_accounts",
    help: "dashboard.rider_accounts_help",
    permission: "papers.check",
    content: <RiderAccountsPage />,
  },
  {
    path: "/paper-rules",
    group: "people",
    icon: "list-checks",
    title: "dashboard.paper_rules",
    help: "dashboard.paper_rules_help",
    permission: "paper_rules.view",
    content: <PaperRulesPage />,
  },
  {
    path: "/rechecks",
    group: "road",
    icon: "refresh-cw",
    title: "dashboard.rechecks",
    help: "dashboard.rechecks_help",
    permission: "dangers.view",
    content: <RechecksPage />,
  },
  {
    path: "/road-letters",
    group: "road",
    icon: "mail",
    title: "dashboard.letters",
    help: "dashboard.letters_help",
    permission: "dangers.view",
    content: <LettersPage />,
  },
  {
    path: "/warnings",
    group: "road",
    icon: "triangle-alert",
    title: "dashboard.warnings",
    help: "dashboard.warnings_help",
    permission: "dangers.view",
    content: <WarningsPage />,
  },
  {
    path: "/rides",
    group: "road",
    icon: "bike",
    title: "dashboard.rides",
    help: "dashboard.rides_help",
    permission: "dangers.view",
    content: <RidesPage />,
  },
  {
    path: "/roads",
    group: "road",
    icon: "route",
    title: "dashboard.roads",
    help: "dashboard.roads_help",
    permission: "dangers.view",
    content: <RoadsPage />,
  },
  {
    path: "/landmarks",
    group: "road",
    icon: "landmark",
    title: "dashboard.landmarks",
    help: "dashboard.landmarks_help",
    permission: "dangers.view",
    content: <LandmarksPage />,
  },
  {
    path: "/corrections",
    group: "road",
    icon: "map-pin",
    title: "dashboard.corrections",
    help: "dashboard.corrections_help",
    permission: "corrections.decide",
    content: <CorrectionsPage />,
  },
  {
    path: "/films",
    group: "road",
    icon: "video",
    title: "dashboard.films",
    help: "dashboard.films_help",
    permission: "rides.record",
    content: <FilmsPage />,
  },
  {
    path: "/marking",
    group: "model",
    icon: "tags",
    title: "dashboard.marking",
    help: "dashboard.marking_help",
    permission: "pictures.mark",
    content: <MarkingPage />,
  },
  {
    path: "/picture-guide",
    group: "model",
    icon: "book-open",
    title: "dashboard.guide",
    help: "dashboard.guide_help",
    permission: "pictures.mark",
    content: <GuidePage />,
  },
  {
    path: "/disagreements",
    group: "model",
    icon: "scale",
    title: "dashboard.disagreements",
    help: "dashboard.disagreements_help",
    permission: "pictures.settle",
    content: <DisagreementsPage />,
  },
  {
    path: "/sets",
    group: "model",
    icon: "layers",
    title: "dashboard.sets",
    help: "dashboard.sets_help",
    permission: "models.manage",
    content: <SetsPage />,
  },
  {
    path: "/models",
    group: "model",
    icon: "brain",
    title: "dashboard.models",
    help: "dashboard.models_help",
    permission: "models.manage",
    content: <ModelsPage />,
  },
  {
    path: "/alerts",
    group: "help",
    icon: "bell",
    title: "dashboard.alerts",
    help: "dashboard.alerts_help",
    permission: "emergency_alerts.answer",
    content: <AlertsPage />,
  },
  {
    path: "/tickets",
    group: "help",
    icon: "headset",
    title: "dashboard.tickets",
    help: "dashboard.tickets_help",
    permission: "support_tickets.answer",
    content: <TicketsPage />,
  },
  {
    path: "/numbers",
    group: "help",
    icon: "siren",
    title: "dashboard.numbers",
    help: "dashboard.numbers_help",
    permission: "emergency_numbers.view",
    content: <NumbersPage />,
  },
  {
    path: "/office-visits",
    group: "help",
    icon: "users",
    title: "dashboard.office_visits",
    help: "dashboard.office_visits_help",
    permission: "support_visits.manage",
    content: <VisitsPage />,
  },
  {
    path: "/offices",
    group: "help",
    icon: "map-pin",
    title: "dashboard.offices",
    help: "dashboard.offices_help",
    permission: "support_visits.manage",
    content: <OfficesPage />,
  },
  {
    path: "/memberships",
    group: "people",
    icon: "user-round-plus",
    title: "dashboard.memberships",
    help: "dashboard.memberships_help",
    permission: "memberships.decide",
    content: <MembershipsPage />,
  },
  {
    path: "/recoveries",
    group: "people",
    icon: "phone",
    title: "dashboard.recoveries",
    help: "dashboard.recoveries_help",
    permission: "accounts.recover",
    content: <RecoveriesPage />,
  },
  {
    path: "/money",
    group: "money",
    icon: "wallet",
    title: "dashboard.money",
    help: "dashboard.money_help",
    permission: "money.view",
    content: <MoneyPage />,
  },
  {
    path: "/payments",
    group: "money",
    icon: "file-text",
    title: "dashboard.payments",
    help: "dashboard.payments_help",
    permission: "money.view",
    content: <PaymentsPage />,
  },
  {
    path: "/refunds",
    group: "money",
    icon: "history",
    title: "dashboard.refunds",
    help: "dashboard.refunds_help",
    permission: "money.view",
    content: <RefundsPage />,
  },
  {
    path: "/payouts",
    group: "money",
    icon: "users",
    title: "dashboard.payouts",
    help: "dashboard.payouts_help",
    permission: "money.view",
    content: <PayoutsPage />,
  },
  {
    path: "/bank-list",
    group: "money",
    icon: "landmark",
    title: "dashboard.bank",
    help: "dashboard.bank_help",
    permission: "money.view",
    content: <BankPage />,
  },
  {
    path: "/company-account",
    group: "money",
    icon: "briefcase",
    title: "dashboard.company",
    help: "dashboard.company_help",
    permission: "money.view",
    content: <CompanyPage />,
  },
  {
    path: "/staff",
    group: "team",
    icon: "shield-check",
    title: "dashboard.staff",
    help: "dashboard.staff_help",
    permission: "staff.view",
    content: <StaffPage />,
  },
  {
    path: "/roles",
    group: "team",
    icon: "key-round",
    title: "dashboard.roles",
    help: "dashboard.roles_help",
    permission: "roles.view",
    content: <RolesPage />,
  },
  {
    path: "/sign-up",
    group: "system",
    icon: "smartphone",
    title: "dashboard.sign_up",
    help: "dashboard.sign_up_help",
    permission: "settings.view",
    content: <SignUpPage />,
  },
  {
    path: "/services",
    group: "system",
    icon: "briefcase",
    title: "dashboard.services",
    help: "dashboard.services_help",
    permission: "services.view",
    content: <ServicesPage />,
  },
  {
    path: "/settings",
    group: "system",
    icon: "sliders-horizontal",
    title: "dashboard.settings",
    help: "dashboard.settings_help",
    permission: "settings.view",
    content: <SettingsPage />,
  },
  {
    path: "/audit",
    group: "system",
    icon: "history",
    title: "dashboard.audit",
    help: "dashboard.audit_help",
    permission: "audit.view",
    content: <AuditPage />,
  },
];
