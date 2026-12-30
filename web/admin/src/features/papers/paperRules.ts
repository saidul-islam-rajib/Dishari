import { useQuery } from "@tanstack/react-query";
import { readIdentity } from "@/shared/session.ts";
import type { PaperKind } from "./papers.ts";

export interface PaperNeed {
  paper: string;
  from: string | null;
}

export interface VehicleRule {
  needs: { vehicle: string; seats: number; isOffered: boolean; papers: PaperNeed[] };
  version: number;
}

export interface PaperRules {
  papers: PaperKind[];
  vehicles: VehicleRule[];
}

export const paperRulesPath = "/admin/paper-rules";
export const paperRulesKey = ["paper-rules"];
export const usePaperRules = () =>
  useQuery({ queryKey: paperRulesKey, queryFn: () => readIdentity<PaperRules>(paperRulesPath) });
