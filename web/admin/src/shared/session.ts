import { useSyncExternalStore } from "react";
import { ApiError, send } from "./api.ts";

type Stage = "starting" | "unreached" | "signedOut" | "signedIn";

export interface SessionState {
  stage: Stage;
  hasExpired: boolean;
}

interface Tokens {
  access_token: string;
}

export interface SignInDetails {
  number: string;
  password: string;
  code: string;
}

type Service = "accounts" | "live" | "evidence" | "support" | "identity" | "payments";

const addressOf = (service: Service) => `/api/${service}`;
const badRequest = 400;
const unauthorized = 401;
const firstServerFault = 500;
const refusals = [badRequest, unauthorized];

let state: SessionState = { stage: "starting", hasExpired: false };
let access: string | undefined;
let renewing: Promise<void> | undefined;
const listeners = new Set<() => void>();

function change(next: SessionState) {
  state = next;
  for (const listener of listeners) {
    listener();
  }
}

export function useSession() {
  return useSyncExternalStore(
    (listener) => {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    () => state,
  );
}

async function exchange(values: Record<string, string>) {
  const response = await send(`${addressOf("accounts")}/connect/token`, {
    method: "POST",
    body: new URLSearchParams({ ...values, keep: "cookie" }),
  });
  access = ((await response.json()) as Tokens).access_token;
}

function renew() {
  renewing ??= exchange({ grant_type: "refresh_token" }).finally(() => {
    renewing = undefined;
  });
  return renewing;
}

export async function startSession() {
  try {
    await renew();
    change({ stage: "signedIn", hasExpired: false });
  } catch (error) {
    const isAnswered = error instanceof ApiError && error.status > 0 && error.status < firstServerFault;
    change({ stage: isAnswered ? "signedOut" : "unreached", hasExpired: false });
  }
}

export async function signIn(details: SignInDetails) {
  await exchange({ grant_type: "staff", ...details });
  change({ stage: "signedIn", hasExpired: false });
}

export async function signOut() {
  await call("POST", "/sessions/sign-out", {});
  access = undefined;
  change({ stage: "signedOut", hasExpired: false });
}

export const call = <T>(method: string, path: string, body?: unknown) =>
  callService<T>("accounts", method, path, body);

export const callLive = <T>(method: string, path: string, body?: unknown) =>
  callService<T>("live", method, path, body);

export const callEvidence = <T>(method: string, path: string, body?: unknown) =>
  callService<T>("evidence", method, path, body);

export const callSupport = <T>(method: string, path: string, body?: unknown) =>
  callService<T>("support", method, path, body);

export const callIdentity = <T>(method: string, path: string, body?: unknown) =>
  callService<T>("identity", method, path, body);

export const callPayments = <T>(method: string, path: string, body?: unknown) =>
  callService<T>("payments", method, path, body);

export const fetchIdentityFile = async (path: string, body: unknown) =>
  (await request("identity", "POST", path, body)).blob();

export const putEvidence = async (path: string, body: Blob, headers: Record<string, string>) => {
  await request("evidence", "PUT", path, body, headers);
};

export const readEvidenceFile = async (path: string) =>
  (await request("evidence", "GET", path, undefined)).blob();

export const sendEvidenceFile = async <T>(path: string, file: Blob): Promise<T> =>
  (await request("evidence", "POST", path, file)).json();

export const fetchEvidenceFile = async (path: string, body: unknown) =>
  (await request("evidence", "POST", path, body)).blob();

async function callService<T>(service: Service, method: string, path: string, body: unknown): Promise<T> {
  const text = await (await request(service, method, path, body)).text();
  return (text ? JSON.parse(text) : undefined) as T;
}

async function request(
  service: Service,
  method: string,
  path: string,
  body: unknown,
  headers: Record<string, string> = {},
): Promise<Response> {
  const attempt = () => sendSigned(service, method, path, body, headers);

  try {
    return await attempt();
  } catch (error) {
    if (!isSignedOut(error)) {
      throw error;
    }
  }

  try {
    await renew();
  } catch (error) {
    if (error instanceof ApiError && refusals.includes(error.status)) {
      expire();
    }

    throw error;
  }

  try {
    return await attempt();
  } catch (error) {
    if (isSignedOut(error)) {
      expire();
    }

    throw error;
  }
}

function expire() {
  access = undefined;
  change({ stage: "signedOut", hasExpired: true });
}

const isSignedOut = (error: unknown) => error instanceof ApiError && error.status === unauthorized;

function sendSigned(
  service: Service,
  method: string,
  path: string,
  body: unknown,
  headers: Record<string, string>,
) {
  const isFile = body instanceof Blob;

  return send(`${addressOf(service)}${path}`, {
    method,
    headers: {
      ...headers,
      ...(access && { Authorization: `Bearer ${access}` }),
      ...(body !== undefined && !isFile && { "Content-Type": "application/json" }),
    },
    ...(body !== undefined && { body: isFile ? body : JSON.stringify(body) }),
  });
}

export const read = <T>(path: string) => call<T>("GET", path);
export const readLive = <T>(path: string) => callLive<T>("GET", path);

export const readSupport = <T>(path: string) => callSupport<T>("GET", path);

export const readEvidence = <T>(path: string) => callEvidence<T>("GET", path);

export const readIdentity = <T>(path: string) => callIdentity<T>("GET", path);

export const readPayments = <T>(path: string) => callPayments<T>("GET", path);
