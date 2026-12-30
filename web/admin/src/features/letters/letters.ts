import { useQueries, useQuery } from "@tanstack/react-query";
import type { Danger } from "@/features/map/dangers.ts";
import type { EmergencyNumber } from "@/features/numbers/numbers.ts";
import type { ReportFile } from "@/features/reviews/reviews.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { usePublicSettings } from "@/shared/publicSettings.ts";
import { readEvidence, readEvidenceFile, readLive, readSupport } from "@/shared/session.ts";
import { usePaged } from "@/shared/ui/paged.tsx";

export interface RoadLetter {
  id: string;
  office: string;
  holes: string[];
  sentAt: string;
}

export interface SeriousHole {
  hole: Danger;
  road: string | null;
  lastLetter: RoadLetter | null;
}

export type RoadOffice = Pick<EmergencyNumber, "id" | "kind" | "office" | "roads">;

export const lettersPath = "/admin/road-letters";
export const lettersKey = ["road-letters"];

export const useSeriousHoles = () =>
  usePaged<SeriousHole>({
    queryKey: [...lettersKey, "holes"],
    path: `${lettersPath}/holes`,
    from: "after",
    idOf: ({ hole }) => hole.id,
    load: readLive,
  });

export const useLetters = () =>
  usePaged<RoadLetter>({
    queryKey: [...lettersKey, "sent"],
    path: lettersPath,
    from: "after",
    idOf: ({ id }) => id,
    load: readLive,
  });

export const useRoadOffices = () =>
  useQuery({
    queryKey: ["road-offices"],
    queryFn: () => readSupport<RoadOffice[]>("/numbers"),
    select: (numbers) => numbers.filter(({ kind }) => kind === "RoadOffice"),
  });

const plain = (name: string) => name.trim().toLocaleLowerCase();

export const looksAfter = ({ roads }: RoadOffice, road: string | null) =>
  road !== null && roads.some((known) => plain(known) === plain(road));

async function readPicture(hole: string) {
  const files = await readEvidence<ReportFile[]>(`/admin/holes/${hole}/files`);
  const picture = files.find(
    ({ kind, state, hidden }) => kind === "Picture" && state === "Checked" && !hidden,
  );
  return picture ? readEvidenceFile(`/admin/uploads/${picture.id}/file`) : null;
}

export function usePictures(holes: string[]) {
  const canSee = useIsAllowed("reports.review");
  const pictures = useQueries({
    queries: holes.map((hole) => ({
      queryKey: ["evidence", "hole-picture", hole],
      queryFn: () => readPicture(hole),
      enabled: canSee,
      gcTime: 0,
      staleTime: Number.POSITIVE_INFINITY,
    })),
  });
  return { canSee, pictures };
}

export function useMapLink() {
  const template = usePublicSettings().data?.["emergency.map_link"];
  return ({ latitude, longitude }: Danger["details"]["place"]) =>
    template?.replace("{latitude}", String(latitude)).replace("{longitude}", String(longitude));
}
