import { useSyncExternalStore } from "react";
import { ApiError, send } from "./api.ts";

type Stage = "starting" | "signedOut" | "signedIn";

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

type Service = "accounts" | "live";

const addressOf = (service: Service) => `/api/${service}`;
const badRequest = 400;
const unauthorized = 401;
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
  } catch {
    change({ stage: "signedOut", hasExpired: false });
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

async function callService<T>(service: Service, method: string, path: string, body: unknown): Promise<T> {
  try {
    return await sendSigned<T>(service, method, path, body);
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
    return await sendSigned<T>(service, method, path, body);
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

async function sendSigned<T>(service: Service, method: string, path: string, body: unknown): Promise<T> {
  const response = await send(`${addressOf(service)}${path}`, {
    method,
    headers: {
      ...(access && { Authorization: `Bearer ${access}` }),
      ...(body !== undefined && { "Content-Type": "application/json" }),
    },
    ...(body !== undefined && { body: JSON.stringify(body) }),
  });
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export const read = <T>(path: string) => call<T>("GET", path);
export const readLive = <T>(path: string) => callLive<T>("GET", path);
