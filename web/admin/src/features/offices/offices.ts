import { useQuery } from "@tanstack/react-query";
import { addValues } from "@/shared/api.ts";
import { readSupport } from "@/shared/session.ts";

export const weekDays = [
  "Sunday",
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday",
] as const;

export type WeekDay = (typeof weekDays)[number];

export interface OfficeHours {
  day: WeekDay;
  from: string;
  to: string;
}

export interface Office {
  id: string;
  name: string;
  address: string;
  hours: OfficeHours[];
  closedOn: string[];
  visitsAtOnce: number;
  version: number;
}

export type VisitState = "Booked" | "Cancelled" | "CancelledByOffice" | "Came" | "Missed";

export interface OfficeVisit {
  id: string;
  number: number;
  accountId: string;
  office: string;
  startsAt: string;
  state: VisitState;
  about: string | null;
  reason: string | null;
}

export const officesPath = "/admin/offices";
export const officesKey = ["offices"];
export const useOffices = () =>
  useQuery({ queryKey: officesKey, queryFn: () => readSupport<Office[]>(officesPath) });

export const visitsPath = "/admin/office-visits";
export const visitsKey = ["office-visits"];
export const useVisits = (day: string) =>
  useQuery({
    queryKey: [...visitsKey, day],
    queryFn: () => readSupport<OfficeVisit[]>(addValues(visitsPath, day ? { day } : {})),
  });
