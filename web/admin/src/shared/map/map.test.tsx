import providers from "@config/settings/shared/maps.json";
import { QueryClientProvider } from "@tanstack/react-query";
import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueries } from "@/shared/queries.ts";
import { FakeServer } from "@/testing/server.tsx";
import type { MapActions, MapLine, MapPoint } from "./adapter.ts";
import { createMapAdapters, MapView } from "./MapView.tsx";

const values = {
  "maps.provider": "google",
  "maps.google_browser_key": "browser-key",
  "maps.start_latitude": "23.8",
  "maps.start_longitude": "90.4",
  "maps.start_zoom": "12",
};
const points: MapPoint[] = [
  { id: "1", latitude: 23.8, longitude: 90.4, title: "Hole one", look: "loud" },
  { id: "2", latitude: 23.81, longitude: 90.4, title: "Hole two", look: "quiet" },
];

const start = (changes = {}) => {
  let current: Record<string, string> = { ...values, ...changes };
  new FakeServer([]).on("GET /settings", () => current);
  return { change: (next: object) => (current = { ...current, ...next }) };
};

const lines: MapLine[] = [
  {
    id: "road",
    title: "Main road",
    look: "known",
    points: [
      { latitude: 23.8, longitude: 90.4 },
      { latitude: 23.81, longitude: 90.4 },
    ],
  },
];

const show = (actions: Partial<MapActions> = {}) =>
  render(
    <QueryClientProvider client={createQueries()}>
      <MapView points={points} lines={lines} adapters={createMapAdapters()} {...actions} />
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
  const heard = new Map<string, (event: object) => void>();
  const data = {
    setStyle: vi.fn(),
    addListener: (name: string, hear: (event: object) => void) => heard.set(`point ${name}`, hear),
    forEach: (each: (feature: object) => void) => [...features].forEach(each),
    remove: (feature: object) => features.delete(feature),
    addGeoJson: ({ features: added }: { features: object[] }) => {
      for (const feature of added) {
        features.add(feature);
      }
    },
  };
  const created = vi.fn();
  const roads = new Set<object>();
  const setRoadStyle = vi.fn();

  class Data {
    setStyle = setRoadStyle;
    addListener(name: string, hear: (event: object) => void) {
      heard.set(`line ${name}`, hear);
    }
    forEach(each: (feature: object) => void) {
      [...roads].forEach(each);
    }
    remove(feature: object) {
      roads.delete(feature);
    }
    addGeoJson({ features: added }: { features: object[] }) {
      for (const feature of added) {
        roads.add(feature);
      }
    }
  }

  class GoogleMap {
    data = data;
    constructor(...given: unknown[]) {
      created(...given);
    }
    addListener(name: string, hear: (event: object) => void) {
      heard.set(`map ${name}`, hear);
    }
  }

  vi.stubGlobal("google", { maps: { importLibrary: async () => ({ Map: GoogleMap, Data }) } });
  return { created, features, heard, roads, setRoadStyle, setStyle: data.setStyle };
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
    expect(document.querySelectorAll(".points [data-id]")).toHaveLength(2);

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

  it("tells which point or place was chosen on Google", async () => {
    start();
    const google = answerAsGoogle();
    const onChoose = vi.fn();
    const onPlace = vi.fn();
    const onLine = vi.fn();
    show({ onChoose, onLine, onPlace });
    await findScript();
    act(() => window.mapIsReady?.());
    await waitFor(() => expect(google.features.size).toBe(2));

    google.heard.get("point click")?.({ feature: { getId: () => "2" } });
    google.heard.get("map click")?.({ latLng: { lat: () => 23.7, lng: () => 90.3 } });
    google.heard.get("map click")?.({ latLng: null });
    google.heard.get("line click")?.({
      feature: { getId: () => "road" },
      latLng: { lat: () => 23.75, lng: () => 90.35 },
    });

    expect(onChoose).toHaveBeenCalledExactlyOnceWith("2");
    expect(onLine).toHaveBeenCalledExactlyOnceWith("road");
    expect(onPlace.mock.calls).toEqual([
      [{ latitude: 23.7, longitude: 90.3 }],
      [{ latitude: 23.75, longitude: 90.35 }],
    ]);
  });

  it("draws road lines on Google, the chosen one on top", async () => {
    start();
    const google = answerAsGoogle();
    show();
    await findScript();
    act(() => window.mapIsReady?.());
    await waitFor(() => expect(google.roads.size).toBe(1));
    expect([...google.roads][0]).toMatchObject({
      id: "road",
      geometry: {
        type: "LineString",
        coordinates: [
          [90.4, 23.8],
          [90.4, 23.81],
        ],
      },
    });
    const style = google.setRoadStyle.mock.calls[0]?.[0];
    const styleOf = (look: string) =>
      style({ getProperty: (name: string) => (name === "look" ? look : "A") });
    expect(styleOf("chosen").zIndex).toBe(1);
    expect(styleOf("quiet").strokeOpacity).toBeLessThan(1);
    expect(styleOf("known").title).toBe("A");
  });

  it("shows points that don't warn more quietly, and the pin on top, on Google", async () => {
    start();
    const google = answerAsGoogle();
    show();
    await findScript();
    act(() => window.mapIsReady?.());
    await waitFor(() => expect(google.features.size).toBe(2));
    const style = google.setStyle.mock.calls[0]?.[0];
    const styleOf = (look: string, type?: string) =>
      style({ getProperty: (name: string) => ({ look, type, title: "A" })[name] });

    expect(styleOf("loud")).toEqual({ title: "A", opacity: 1, zIndex: 0 });
    expect(styleOf("loud", "pothole").icon).toMatch(/^data:image\/svg/);
    expect(styleOf("loud", "pothole").icon).not.toBe(styleOf("quiet", "pothole").icon);
    expect(styleOf("loud", "pothole").icon).not.toBe(styleOf("loud", "water").icon);
    expect(styleOf("pin", "pothole").icon).toBeUndefined();
    expect(styleOf("quiet").opacity).toBeLessThan(1);
    expect(styleOf("pin").zIndex).toBe(1);
  });

  it("tells which point or place was chosen on the test map", async () => {
    start({ "maps.provider": "test" });
    const onChoose = vi.fn();
    const onPlace = vi.fn();
    const onLine = vi.fn();
    show({ onChoose, onLine, onPlace });
    const picture = await screen.findByRole("img", { name: /Test map/ });
    await waitFor(() => expect(picture.querySelectorAll(".points [data-id]")).toHaveLength(2));
    vi.spyOn(picture, "getBoundingClientRect").mockReturnValue(new DOMRect(10, 20, 400, 200));

    fireEvent.click(picture.querySelector(".points .quiet") as Element);
    fireEvent.click(picture, { clientX: 210, clientY: 120 });
    fireEvent.click(picture, { clientX: 310, clientY: 70 });

    expect(onChoose).toHaveBeenCalledExactlyOnceWith("2");
    expect(onPlace).toHaveBeenNthCalledWith(1, { latitude: 23.8, longitude: 90.4 });
    const [far] = onPlace.mock.calls[1] ?? [];
    expect(far.latitude).toBeCloseTo(23.8 + 360 / 2 ** 11 / 4);
    expect(far.longitude).toBeCloseTo(90.4 + 360 / 2 ** 11 / 2);

    fireEvent.click(picture.querySelector("polyline.known") as Element, { clientX: 210, clientY: 120 });
    expect(onLine).toHaveBeenCalledExactlyOnceWith("road");
    expect(onPlace).toHaveBeenLastCalledWith({ latitude: 23.8, longitude: 90.4 });
  });
});
