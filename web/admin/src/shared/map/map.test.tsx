import providers from "@config/settings/shared/maps.json";
import { QueryClientProvider } from "@tanstack/react-query";
import { act, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueries } from "@/shared/queries.ts";
import { FakeServer, open } from "@/testing/server.tsx";
import type { MapPoint } from "./adapter.ts";
import { createMapAdapters, MapView } from "./MapView.tsx";

const values = {
  "maps.provider": "google",
  "maps.google_browser_key": "browser-key",
  "maps.start_latitude": "23.8",
  "maps.start_longitude": "90.4",
  "maps.start_zoom": "12",
};
const points: MapPoint[] = [
  { id: "1", latitude: 23.8, longitude: 90.4, title: "Hole one" },
  { id: "2", latitude: 23.81, longitude: 90.4, title: "Hole two" },
];

const start = (changes = {}) => {
  let current: Record<string, string> = { ...values, ...changes };
  new FakeServer(["map.view"]).on("GET /settings", () => current);
  return { change: (next: object) => (current = { ...current, ...next }) };
};

const show = (shownPoints = points) =>
  render(
    <QueryClientProvider client={createQueries()}>
      <MapView points={shownPoints} adapters={createMapAdapters()} />
    </QueryClientProvider>,
  );

const findScript = () =>
  waitFor(() => {
    const script = document.head.querySelector<HTMLScriptElement>("script[src*=callback]");
    expect(script).not.toBeNull();
    return script as HTMLScriptElement;
  });

function answerAsGoogle() {
  const features = new Set<object>();
  const data = {
    setStyle: vi.fn(),
    forEach: (each: (feature: object) => void) => [...features].forEach(each),
    remove: (feature: object) => features.delete(feature),
    addGeoJson: ({ features: added }: { features: object[] }) => {
      for (const feature of added) {
        features.add(feature);
      }
    },
  };
  const created = vi.fn();

  class GoogleMap {
    data = data;
    constructor(...given: unknown[]) {
      created(...given);
    }
  }

  vi.stubGlobal("google", { maps: { importLibrary: async () => ({ Map: GoogleMap }) } });
  return { created, features };
}

afterEach(() => {
  for (const script of document.head.querySelectorAll("script")) {
    script.remove();
  }

  vi.unstubAllGlobals();
  vi.useRealTimers();
});

describe("the map", () => {
  it("has an adapter for every choice in the settings", () => {
    const choices = providers.find((setting) => setting.key === "maps.provider")?.choices;

    expect(Object.keys(createMapAdapters())).toEqual(choices);
  });

  it("shows Google with the points", async () => {
    start();
    const google = answerAsGoogle();
    show();
    const script = await findScript();
    expect(new URL(script.src).searchParams.get("key")).toBe("browser-key");
    act(() => window.mapIsReady?.());

    await waitFor(() => expect(google.features.size).toBe(2));
    expect(google.created).toHaveBeenCalledWith(expect.anything(), {
      center: { lat: 23.8, lng: 90.4 },
      zoom: 12,
    });
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.getByRole("cell", { name: "Hole one" })).toBeVisible();
  });

  it("shows the test map when the key is missing", async () => {
    start({ "maps.google_browser_key": "" });
    show();

    expect(await screen.findByRole("alert")).toHaveTextContent("Google Maps has no key yet");
    expect(await screen.findByRole("img", { name: "Test map around 23.8, 90.4" })).toBeVisible();
    expect(document.head.querySelector("script")).toBeNull();
  });

  it("shows the test map when Google refuses the key", async () => {
    start();
    answerAsGoogle();
    show();
    await findScript();
    act(() => window.mapIsReady?.());
    await waitFor(() => expect(document.querySelector(".google-map")).not.toBeNull());

    act(() => window.gm_authFailure?.());

    expect(await screen.findByRole("alert")).toHaveTextContent("Google refused the map key");
    await waitFor(() => expect(document.querySelector(".google-map")).toBeNull());
    expect(screen.getByRole("img", { name: /Test map/ })).toBeVisible();
  });

  it("shows the test map when the company is down, and works on the next try", async () => {
    start();
    const google = answerAsGoogle();
    show();
    (await findScript()).onerror?.(new Event("error"));
    expect(await screen.findByRole("alert")).toHaveTextContent("doesn't answer");

    await userEvent.click(screen.getByRole("button", { name: "Try again" }));
    await findScript();
    act(() => window.mapIsReady?.());

    await waitFor(() => expect(google.features.size).toBe(2));
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.queryByRole("img", { name: /Test map/ })).toBeNull();
  });

  it("does not wait forever", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    start();
    show();
    await findScript();

    await act(() => vi.advanceTimersByTimeAsync(16_000));

    expect(await screen.findByRole("alert")).toHaveTextContent("doesn't answer");
  });

  it("changes to the test map and to an unknown one with the setting alone", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const settings = start({ "maps.google_browser_key": "" });
    show();
    await screen.findByRole("alert");

    settings.change({ "maps.provider": "test" });
    await act(() => vi.advanceTimersByTimeAsync(31_000));
    await waitFor(() => expect(screen.queryByRole("alert")).toBeNull());
    expect(document.querySelectorAll(".test-map")).toHaveLength(1);
    expect(document.querySelectorAll(".test-map circle")).toHaveLength(2);

    settings.change({ "maps.provider": "other" });
    await act(() => vi.advanceTimersByTimeAsync(31_000));
    expect(await screen.findByRole("alert")).toHaveTextContent("isn't built in yet");
  });

  it("asks for a reload when the key changes", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const settings = start();
    answerAsGoogle();
    show();
    await findScript();
    act(() => window.mapIsReady?.());
    settings.change({ "maps.google_browser_key": "second" });
    await act(() => vi.advanceTimersByTimeAsync(31_000));

    expect(await screen.findByRole("alert")).toHaveTextContent("Load this page again");
  });

  it("leaves nothing behind when it closes before Google answers", async () => {
    start();
    const google = answerAsGoogle();
    const { unmount } = show();
    await findScript();
    unmount();
    await act(async () => window.mapIsReady?.());

    expect(document.querySelector(".google-map")).toBeNull();
    expect(google.features.size).toBe(0);
  });

  it("says when there are no points", async () => {
    start({ "maps.provider": "test" });
    await open("/map");

    expect(await screen.findByText("There is nothing on the map yet.")).toBeVisible();
  });
});
