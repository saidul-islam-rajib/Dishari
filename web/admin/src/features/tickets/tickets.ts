import { useWatched } from "@/shared/useWatched.ts";

export type TicketKind = "Hurt" | "Safety" | "Danger" | "Account" | "App" | "Fake" | "Other" | "Ride";

export type TicketState = "Open" | "Answered" | "Closed";

export type TicketStepKind = "Given" | "PassedOnLate" | "Called" | "Closed" | "OpenedAgain" | "LookedAgain";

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
  isSerious: boolean;
  tripId: string | null;
  complaint: string | null;
  isSecondLook: boolean;
}

export interface RidePlace {
  latitude: number;
  longitude: number;
  name: string | null;
}

export interface RideFacts {
  isRider: boolean;
  bookedAt: string;
  arrivedAt: string | null;
  startedAt: string | null;
  endedAt: string | null;
  booked: RidePlace[];
  left: RidePlace | null;
  leftMetresAway: number | null;
  bookedMetres: number;
  drivenMetres: number | null;
  price: { kind: string; paisa: number }[];
  totalPaisa: number;
  toPayPaisa: number;
  customerSaysPaid: boolean;
  riderSaysPaid: boolean;
}

export interface TicketForTeam {
  ticket: TicketRow;
  phoneNumber: string | null;
  messages: { id: string; isFromTeam: boolean; name: string | null; text: string; at: string }[];
  steps: { kind: TicketStepKind; by: string | null; to: string | null; isByRider: boolean; at: string }[];
  ride: RideFacts | null;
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
