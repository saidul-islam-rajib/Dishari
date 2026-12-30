import { useWatched } from "@/shared/useWatched.ts";

export type TicketKind = "Hurt" | "Safety" | "Danger" | "Account" | "App" | "Fake" | "Other";

export type TicketState = "Open" | "Answered" | "Closed";

export type TicketStepKind = "Given" | "PassedOnLate" | "Called" | "Closed" | "OpenedAgain";

export interface TicketRow {
  id: string;
  number: number;
  kind: TicketKind;
  state: TicketState;
  inCharge: string | null;
  wantsCall: boolean;
  openedAt: string;
  changedAt: string;
  answerBy: string | null;
  isLate: boolean;
}

export interface TicketForTeam {
  ticket: TicketRow;
  phoneNumber: string | null;
  messages: { id: string; isFromTeam: boolean; name: string | null; text: string; at: string }[];
  steps: { kind: TicketStepKind; by: string | null; to: string | null; isByRider: boolean; at: string }[];
}

export interface TicketMember {
  accountId: string;
  name: string | null;
  open: number;
  isOnDuty: boolean;
  isSenior: boolean;
}

export const ticketsPath = "/admin/tickets";
export const ticketsKey = ["tickets"];

const lookSetting = "tickets.look_seconds";

export const useTickets = () => useWatched<TicketRow[]>(ticketsKey, ticketsPath, lookSetting);

export const useTicket = (id: string) =>
  useWatched<TicketForTeam>([...ticketsKey, id], `${ticketsPath}/${id}`, lookSetting);

export const useMembers = () =>
  useWatched<TicketMember[]>([...ticketsKey, "members"], `${ticketsPath}/members`, lookSetting);
