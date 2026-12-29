import type { ReactNode } from "react";
import { AuditPage } from "@/features/audit/AuditPage.tsx";
import { FilmsPage } from "@/features/films/FilmsPage.tsx";
import { HoleMapPage } from "@/features/map/HoleMapPage.tsx";
import { RechecksPage } from "@/features/map/RechecksPage.tsx";
import { RidesPage } from "@/features/map/RidesPage.tsx";
import { WarningsPage } from "@/features/map/WarningsPage.tsx";
import { MembershipsPage } from "@/features/requests/MembershipsPage.tsx";
import { RecoveriesPage } from "@/features/requests/RecoveriesPage.tsx";
import { ReviewsPage } from "@/features/reviews/ReviewsPage.tsx";
import { DoubtedPage } from "@/features/riders/DoubtedPage.tsx";
import { RidersPage } from "@/features/riders/RidersPage.tsx";
import { RolesPage } from "@/features/roles/RolesPage.tsx";
import { SettingsPage } from "@/features/settings/SettingsPage.tsx";
import { SignUpPage } from "@/features/sign-up/SignUpPage.tsx";
import { StaffPage } from "@/features/staff/StaffPage.tsx";
import type { Permission } from "@/shared/permissions.ts";
import type { TextKey } from "@/shared/texts.ts";
import { RoadsPage } from "./roads/RoadsPage.tsx";

export interface MenuPage {
  path: string;
  title: TextKey;
  help: TextKey;
  permission: Permission;
  content: ReactNode;
}

export const menuPages: MenuPage[] = [
  {
    path: "/map",
    title: "dashboard.map",
    help: "dashboard.map_help",
    permission: "dangers.view",
    content: <HoleMapPage />,
  },
  {
    path: "/reviews",
    title: "dashboard.reviews",
    help: "dashboard.reviews_help",
    permission: "reports.review",
    content: <ReviewsPage />,
  },
  {
    path: "/doubted",
    title: "dashboard.doubted",
    help: "dashboard.doubted_help",
    permission: "reports.review",
    content: <DoubtedPage />,
  },
  {
    path: "/riders",
    title: "dashboard.riders",
    help: "dashboard.riders_help",
    permission: "riders.manage",
    content: <RidersPage />,
  },
  {
    path: "/rechecks",
    title: "dashboard.rechecks",
    help: "dashboard.rechecks_help",
    permission: "dangers.view",
    content: <RechecksPage />,
  },
  {
    path: "/warnings",
    title: "dashboard.warnings",
    help: "dashboard.warnings_help",
    permission: "dangers.view",
    content: <WarningsPage />,
  },
  {
    path: "/rides",
    title: "dashboard.rides",
    help: "dashboard.rides_help",
    permission: "dangers.view",
    content: <RidesPage />,
  },
  {
    path: "/roads",
    title: "dashboard.roads",
    help: "dashboard.roads_help",
    permission: "dangers.view",
    content: <RoadsPage />,
  },
  {
    path: "/films",
    title: "dashboard.films",
    help: "dashboard.films_help",
    permission: "rides.record",
    content: <FilmsPage />,
  },
  {
    path: "/memberships",
    title: "dashboard.memberships",
    help: "dashboard.memberships_help",
    permission: "memberships.decide",
    content: <MembershipsPage />,
  },
  {
    path: "/recoveries",
    title: "dashboard.recoveries",
    help: "dashboard.recoveries_help",
    permission: "accounts.recover",
    content: <RecoveriesPage />,
  },
  {
    path: "/staff",
    title: "dashboard.staff",
    help: "dashboard.staff_help",
    permission: "staff.view",
    content: <StaffPage />,
  },
  {
    path: "/roles",
    title: "dashboard.roles",
    help: "dashboard.roles_help",
    permission: "roles.view",
    content: <RolesPage />,
  },
  {
    path: "/sign-up",
    title: "dashboard.sign_up",
    help: "dashboard.sign_up_help",
    permission: "settings.view",
    content: <SignUpPage />,
  },
  {
    path: "/settings",
    title: "dashboard.settings",
    help: "dashboard.settings_help",
    permission: "settings.view",
    content: <SettingsPage />,
  },
  {
    path: "/audit",
    title: "dashboard.audit",
    help: "dashboard.audit_help",
    permission: "audit.view",
    content: <AuditPage />,
  },
];
