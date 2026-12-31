import waiting from "@config/waiting.json";
import { act, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { menuPages } from "@/features/pages.tsx";
import { ApiError, send } from "@/shared/api.ts";
import { Loaded, Loading, type Reading, Safe } from "@/shared/ui/states.tsx";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";

const second = 1000;
const refused = (status: number, code = "request.unexpected") => new ApiError(status, [{ code }]);
const nothing: Reading<string> = { data: undefined, error: null, refetch: vi.fn() };
const show = (query: Partial<Reading<string>>) =>
  render(<Loaded query={{ ...nothing, ...query }}>{(text) => <p>{text}</p>}</Loaded>);

afterEach(() => {
  vi.useRealTimers();
});

describe("a page that loads", () => {
  it("shows no shapes at once, then shapes, then says that it is slow", () => {
    vi.useFakeTimers();
    const { container } = render(<Loading />);
    const shapes = () => container.querySelector(".bones");
    expect(shapes()).toBeNull();

    act(() => vi.advanceTimersByTime(waiting.shapesAfterSeconds * second));
    expect(shapes()).toHaveAttribute("aria-hidden", "true");
    expect(screen.getByRole("status")).toHaveTextContent("Loading");

    act(() => vi.advanceTimersByTime(waiting.slowSeconds * second));
    expect(screen.getByRole("status")).toHaveTextContent("This takes longer than usual");
  });

  it.each([
    [0, "dashboard.no_connection", "No connection", "There is no connection to the server"],
    [0, "dashboard.no_answer", "No connection", "didn't answer in time"],
    [403, "request.not_allowed", "You can't open this page", "Your roles don't include it"],
    [404, "request.unknown", "This isn't available", "the link is old"],
    [500, "request.unexpected", "This didn't load", "The problem is on our side"],
    [503, "request.service_off", "This didn't load", "The problem is on our side"],
  ])("explains the answer %s %s and tries again", async (status, code, title, help) => {
    const refetch = vi.fn();
    show({ error: refused(status, code), refetch });

    expect(screen.getByRole("alert")).toHaveTextContent(title);
    expect(screen.getByRole("alert")).toHaveTextContent(help);
    await userEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(refetch).toHaveBeenCalledOnce();
  });

  it("never shows an error of the program itself", () => {
    show({ error: new TypeError("x is undefined") });

    expect(screen.getByRole("alert")).toHaveTextContent("This didn't load");
    expect(screen.queryByText(/undefined/)).toBeNull();
  });

  it("says that there is no connection when the computer is offline", () => {
    show({ fetchStatus: "paused" });
    expect(screen.getByRole("alert")).toHaveTextContent("No connection");
  });

  it("keeps old data with its time when it can't be refreshed", async () => {
    const refetch = vi.fn();
    const dataUpdatedAt = new Date(new Date().getFullYear(), 0, 5, 17, 12).getTime();
    const { rerender } = show({ data: "old", error: refused(0), dataUpdatedAt, refetch });

    expect(screen.getByText("old")).toBeVisible();
    expect(screen.getByRole("alert")).toHaveTextContent(/No connection\. You see what was loaded at .*5:12/);
    await userEvent.click(screen.getByRole("button", { name: "Try now" }));
    expect(refetch).toHaveBeenCalledOnce();

    rerender(
      <Loaded query={{ data: "old", error: refused(500), dataUpdatedAt, refetch }}>{(it) => it}</Loaded>,
    );
    expect(screen.getByRole("alert")).toHaveTextContent("This could not be refreshed");

    rerender(<Loaded query={{ data: "new", error: null, dataUpdatedAt, refetch }}>{(it) => it}</Loaded>);
    expect(screen.queryByRole("alert")).toBeNull();
  });
});

function Bad(): never {
  throw new Error("broken");
}

describe("a page that breaks", () => {
  it("shows a way on, and works again on another page", () => {
    vi.spyOn(console, "error").mockImplementation(() => undefined);
    const { rerender } = render(
      <Safe place="/bad">
        <Bad />
      </Safe>,
    );
    expect(screen.getByRole("alert")).toHaveTextContent("Something went wrong on this page");
    expect(screen.queryByText("broken")).toBeNull();

    rerender(<Safe place="/good">fine</Safe>);
    expect(screen.getByText("fine")).toBeVisible();
  });
});

describe("a request", () => {
  const neverAnswers = (_: string, { signal }: RequestInit) =>
    new Promise<Response>((_resolve, refuse) => {
      signal?.addEventListener("abort", () => refuse(new DOMException("stopped", "AbortError")));
    });

  it("that only reads stops after the set time", async () => {
    vi.useFakeTimers();
    vi.stubGlobal("fetch", neverAnswers);
    const answer = send("/api/live/hole-map", { method: "GET" }).catch((error: ApiError) => error.problems);
    await vi.advanceTimersByTimeAsync(waiting.stopSeconds * second);

    expect(await answer).toEqual([{ code: "dashboard.no_answer" }]);
  });

  it("that changes something is never stopped half way", async () => {
    vi.useFakeTimers();
    const fetch = vi.fn((_path: string, _init: RequestInit) => new Promise<Response>(() => {}));
    vi.stubGlobal("fetch", fetch);
    send("/api/payments/admin/refunds", { method: "POST" });
    await vi.advanceTimersByTimeAsync(waiting.stopSeconds * second);

    expect(fetch.mock.calls[0]?.[1].signal).toBeUndefined();
  });
});

describe("the start", () => {
  it.each([
    [
      "no answer",
      () => {
        throw new TypeError("offline");
      },
    ],
    ["a server that is off", () => new Refusal(503, { code: "request.service_off" })],
  ])("keeps the person signed in after %s", async (_name, answer) => {
    const server = new FakeServer(["one.read"]).on("POST /connect/token", answer);
    const user = await open("/", []);
    expect(await screen.findByRole("heading", { name: "We can't reach the server" })).toBeVisible();
    expect(screen.queryByRole("button", { name: "Sign in" })).toBeNull();

    server.on("POST /connect/token", () => server.issue());
    await user.click(screen.getByRole("button", { name: "Try again" }));
    expect(await screen.findByText("Amina")).toBeVisible();
  });
});

describe("every page in the menu", () => {
  const rights = menuPages.map(({ permission }) => permission);
  const shows = () => document.querySelector("#content")?.textContent ?? "";

  it.each(menuPages.map(({ path }) => path))(
    "%s is never blank or stuck when its service is off",
    async (path) => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      const server = new FakeServer(rights);
      server.otherwise = () => new Refusal(503, { code: "request.service_off" });
      await open(path, menuPages);

      await act(() => vi.advanceTimersByTimeAsync(waiting.stopSeconds * second));

      expect(screen.getAllByRole("heading").length).toBeGreaterThan(0);
      expect(screen.queryByText(/^Loading$|takes longer than usual/)).toBeNull();
      expect(shows()).not.toBe("");
      expect(shows()).not.toMatch(/undefined|TypeError|\[object|Something went wrong on this page/);
    },
  );
});
