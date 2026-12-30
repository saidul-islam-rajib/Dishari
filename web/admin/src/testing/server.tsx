import { render } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router";
import { vi } from "vitest";
import { App } from "@/App.tsx";
import type { MenuPage } from "@/features/pages.tsx";
import { startSession } from "@/shared/session.ts";

export interface Call {
  method: string;
  path: string;
  query: URLSearchParams;
  body: unknown;
  signedAs: string | null;
}

type Answer = (call: Call) => unknown;

export class Refusal {
  readonly status: number;
  readonly errors: unknown[];

  constructor(status: number, ...errors: unknown[]) {
    this.status = status;
    this.errors = errors;
  }
}

const prefix = /^\/api\/(accounts|live|evidence|support|identity|payments)/;

export class FakeServer {
  readonly calls: Call[] = [];
  private readonly answers = new Map<string, Answer>();
  private tokens = 0;

  constructor(permissions: string[] = []) {
    this.on("POST /connect/token", () => this.issue());
    this.on("GET /account/permissions", () => permissions);
    this.on("GET /account", () => ({ id: "me", name: "Amina", number: "+8801700000001" }));
    this.on("POST /sessions/sign-out", () => undefined);
    vi.stubGlobal("fetch", (path: string, init: RequestInit) => this.receive(path, init));
  }

  on(route: string, answer: Answer) {
    this.answers.set(route, answer);
    return this;
  }

  issue() {
    this.tokens += 1;
    return { access_token: `token-${this.tokens}` };
  }

  sent(route: string) {
    return this.calls.filter((call) => `${call.method} ${call.path}` === route);
  }

  private async receive(address: string, init: RequestInit) {
    const url = new URL(address, "http://localhost");
    const text = init.body?.toString();
    const headers = new Headers(init.headers);
    const call: Call = {
      method: init.method ?? "GET",
      path: url.pathname.replace(prefix, ""),
      query: url.searchParams,
      body:
        text && headers.has("Content-Type")
          ? JSON.parse(text)
          : Object.fromEntries(new URLSearchParams(text)),
      signedAs: headers.get("Authorization"),
    };
    this.calls.push(call);
    const answer = this.answers.get(`${call.method} ${call.path}`);

    if (!answer) {
      return Response.json({ errors: [{ code: "request.unknown" }] }, { status: 404 });
    }

    const result = await answer(call);

    if (result instanceof Refusal) {
      return Response.json({ errors: result.errors }, { status: result.status });
    }

    return result instanceof Response
      ? result
      : new Response(result === undefined ? null : JSON.stringify(result));
  }
}

export async function open(path: string, pages?: MenuPage[]) {
  await startSession();
  const user = userEvent.setup();
  render(
    <MemoryRouter initialEntries={[path]}>
      <App {...(pages && { pages })} />
    </MemoryRouter>,
  );
  return user;
}
