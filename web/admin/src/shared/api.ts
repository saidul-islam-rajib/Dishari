import waiting from "@config/waiting.json";
import { hasText, type TextKey, type TextValues, type Write } from "./texts.ts";

export interface Problem {
  code: string;
  field?: string | null;
  details?: TextValues;
}

export class ApiError extends Error {
  readonly status: number;
  readonly problems: Problem[];

  constructor(status: number, problems: Problem[]) {
    super(problems.map((problem) => problem.code).join(", "));
    this.status = status;
    this.problems = problems;
  }
}

export interface PageOf<T> {
  items: T[];
  hasMore: boolean;
}

const unexpected: TextKey = "request.unexpected";
const noConnection: TextKey = "dashboard.no_connection";
const noAnswer: TextKey = "dashboard.no_answer";
const second = 1000;

export function explain(problem: Problem, write: Write) {
  return write(hasText(problem.code) ? problem.code : unexpected, problem.details);
}

export function findProblems(error: unknown): Problem[] {
  return error instanceof ApiError ? error.problems : [{ code: unexpected }];
}

export async function send(path: string, init: RequestInit): Promise<Response> {
  const waits = new AbortController();
  const isReading = init.method === "GET";
  const timer = isReading ? setTimeout(() => waits.abort(), waiting.stopSeconds * second) : undefined;
  let response: Response;

  try {
    response = await fetch(path, {
      ...init,
      credentials: "same-origin",
      ...(isReading && { signal: waits.signal }),
    });
  } catch {
    throw new ApiError(0, [{ code: waits.signal.aborted ? noAnswer : noConnection }]);
  } finally {
    clearTimeout(timer);
  }

  if (!response.ok) {
    throw new ApiError(response.status, await readProblems(response));
  }

  return response;
}

async function readProblems(response: Response): Promise<Problem[]> {
  try {
    const body = await response.json();
    return body.errors?.length ? body.errors : [{ code: unexpected }];
  } catch {
    return [{ code: unexpected }];
  }
}

export function addValues(path: string, values: Record<string, string | number | null | undefined>) {
  const given = Object.entries(values).filter(
    ([, value]) => value !== undefined && value !== null && value !== "",
  );
  const query = new URLSearchParams(given.map(([key, value]) => [key, String(value)]));
  return query.size > 0 ? `${path}?${query}` : path;
}
