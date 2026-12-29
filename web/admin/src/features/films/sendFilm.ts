import cameras from "@config/other-cameras.json";
import kinds from "@config/upload-kinds.json";
import { ApiError } from "@/shared/api.ts";
import { callEvidence, putEvidence } from "@/shared/session.ts";
import type { RoutePoint } from "./route.ts";

const second = 1000;
const firstServerFault = 500;
const quicktime = "video/quicktime";
const [usualType = ""] = kinds.Video;

export interface Mark {
  id: string;
  atMs: number;
  speed: number;
  strength: number;
  startsDown: boolean;
  shape: number[];
}

export interface Film {
  rideId: string;
  uploadId: string;
  file: File;
  startedAt: number;
  length: number;
  route: RoutePoint[];
  marks: Mark[];
}

interface Upload {
  state: string;
  kept: number[];
}

const toText = (bytes: ArrayBuffer) =>
  [...new Uint8Array(bytes)].map((byte) => byte.toString(16).padStart(2, "0")).join("");

const hash = async (bytes: ArrayBuffer | Uint8Array<ArrayBuffer>) => crypto.subtle.digest("SHA-256", bytes);

const typeOf = (file: File) =>
  kinds.Video.includes(file.type)
    ? file.type
    : file.name.toLowerCase().endsWith(".mov")
      ? quicktime
      : usualType;

async function repeat(work: () => Promise<void>) {
  for (let tries = 1; ; tries += 1) {
    try {
      await work();
      return;
    } catch (error) {
      const isPassing = error instanceof ApiError && (error.status === 0 || error.status >= firstServerFault);

      if (!isPassing || tries === cameras.tries) {
        throw error;
      }

      await new Promise((resolve) => setTimeout(resolve, cameras.waitSeconds * second * tries));
    }
  }
}

export async function sendFile(
  id: string,
  file: File,
  partBytes: number,
  onProgress: (share: number) => void,
) {
  const parts = Array.from({ length: Math.ceil(file.size / partBytes) }, (_, index) =>
    file.slice(index * partBytes, (index + 1) * partBytes),
  );
  const prints: ArrayBuffer[] = [];

  for (const part of parts) {
    prints.push(await hash(await part.arrayBuffer()));
  }

  const all = new Uint8Array(await new Blob(prints).arrayBuffer());
  const upload = await callEvidence<Upload>("POST", "/uploads", {
    id,
    contentType: typeOf(file),
    bytes: file.size,
    partBytes,
    fingerprint: toText(await hash(all)),
  });

  if (upload.state !== "Open") {
    return;
  }

  for (const [index, part] of parts.entries()) {
    const number = index + 1;

    if (!upload.kept.includes(number)) {
      const print = toText(prints[index] ?? new ArrayBuffer());
      await repeat(() => putEvidence(`/uploads/${id}/parts/${number}`, part, { "Part-Fingerprint": print }));
    }

    onProgress(number / parts.length);
  }

  await callEvidence("POST", "/uploads/finish", { id });
}

export function describeRide({ rideId, uploadId, startedAt, length, route, marks }: Film) {
  const edge = cameras.edgeSeconds * second;
  const used = route.filter(({ at }) => at >= startedAt - edge && at <= startedAt + length + edge);
  const start = Math.min(startedAt, used[0]?.at ?? startedAt);
  const videoStart = startedAt - start;
  return {
    id: rideId,
    startedAt: new Date(start).toISOString(),
    endedAt: new Date(Math.max(startedAt + length, used.at(-1)?.at ?? 0)).toISOString(),
    parts: [{ uploadId, startedMs: videoStart, endedMs: videoStart + length }],
    points: used.map(({ at, ...point }) => ({ ...point, atMs: at - start })),
    bumps: marks.map(({ id: _, atMs, ...mark }) => ({ ...mark, atMs: videoStart + atMs })),
  };
}

export async function sendFilm(film: Film, partBytes: number, onProgress: (share: number) => void) {
  await callEvidence("POST", "/rides", describeRide(film));
  await sendFile(film.uploadId, film.file, partBytes, onProgress);
}
