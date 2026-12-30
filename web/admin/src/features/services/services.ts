import { useQuery } from "@tanstack/react-query";
import { readIdentity } from "@/shared/session.ts";

export interface Licence {
  number: string;
  givenBy: string;
  firstDay: string;
  lastDay: string;
}

export interface CompanyService {
  service: string;
  texts: Record<string, { name: string; help: string }>;
  licence: Licence | null;
  isOn: boolean;
  isOpen: boolean;
  version: number;
}

export const servicesPath = "/admin/services";
export const servicesKey = ["services"];
export const useServices = () =>
  useQuery({ queryKey: servicesKey, queryFn: () => readIdentity<CompanyService[]>(servicesPath) });
