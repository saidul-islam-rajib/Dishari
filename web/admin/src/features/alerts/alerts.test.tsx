import { screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { Bell, bell } from "@/shared/ui/bell.ts";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { AlertForTeam, AlertRow, Duty } from "./alerts.ts";

const waiting: AlertRow = {
  id: "a1",
  source: "Button",
  isPractice: false,
  state: "Open",
  raisedAt: "2027-01-01T00:00:05Z",
  receivedAt: "2027-01-01T00:00:06Z",
  place: "Invented Road, near Invented Tower",
  takenBy: null,
  warnings: 0,
  closedAt: null,
  result: null,
};

const details: AlertForTeam = {
  alert: waiting,
  place: {
    latitude: 23.75,
    longitude: 90.39,
    accuracyMetres: 7.6,
    at: "2027-01-01T00:00:04Z",
    words: waiting.place,
  },
  mapLink: "https://map.example/?q=23.75,90.39",
  number: null,
  emergencyNumber: "01000000001",
  contacts: [{ id: "c1", name: "Mina", state: "Sent", number: null }],
  steps: [],
  note: null,
  question: null,
};

const mine: AlertForTeam = {
  ...details,
  alert: { ...waiting, takenBy: "me" },
  number: "+8801000000002",
  contacts: [
    { id: "c1", name: "Mina", state: "Sent", number: "+8801000000003" },
    { id: "c2", name: "Rafi", state: "Failed", number: null },
  ],
  steps: [
    { kind: "WarnedAgain", at: "2027-01-01T00:02:06Z", by: null, contact: null },
    { kind: "TakenOver", at: "2027-01-01T00:02:16Z", by: "me", contact: null },
    { kind: "CalledContact", at: "2027-01-01T00:02:26Z", by: "other", contact: "Mina" },
  ],
};

const offDuty: Duty = { until: null, onDuty: [] };
const until = "2027-01-01T12:00:00Z";
const onDuty: Duty = { until, onDuty: [{ accountId: "me", since: until, until }] };

let duty: Duty;
let shown: AlertForTeam;
let isReady: boolean;

const start = (alerts: AlertRow[], permissions = ["emergency_alerts.answer"]) =>
  new FakeServer(permissions)
    .on("GET /settings", () => ({ "duty.look_seconds": "5" }))
    .on("GET /admin/duty", () => duty)
    .on("GET /admin/alerts", () => alerts)
    .on("GET /admin/alerts/a1", () => shown)
    .on("POST /admin/duty/begin", () => {
      duty = onDuty;
    })
    .on("POST /admin/duty/end", () => {
      duty = offDuty;
    })
    .on("POST /admin/alerts/practice", () => undefined)
    .on("POST /admin/alerts/call", () => shown)
    .on("POST /admin/alerts/close", () => shown)
    .on("POST /admin/alerts/take", () => {
      shown = mine;
    });

beforeEach(() => {
  duty = offDuty;
  shown = details;
  isReady = true;
  vi.spyOn(bell, "isReady", "get").mockImplementation(() => isReady);
  vi.spyOn(bell, "ring").mockImplementation(() => isReady);
  vi.spyOn(bell, "prepare").mockImplementation(async () => {
    isReady = true;
    return true;
  });
});

afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
});

const openAlert = async () => {
  const user = await open("/alerts");
  const card = within(await screen.findByRole("article", { name: "Emergency button" }));
  await user.click(card.getByRole("button", { name: "Open" }));
  return { user, dialog: within(await screen.findByRole("dialog")) };
};

describe("a new alert", () => {
  it("is seen and heard within seconds on every page", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    duty = onDuty;
    const alerts: AlertRow[] = [];
    start(alerts);
    await open("/");
    expect(await screen.findAllByRole("link", { name: /Emergency alerts/ })).not.toHaveLength(0);
    expect(screen.queryByText(/nobody has taken/)).toBeNull();
    expect(bell.ring).not.toHaveBeenCalled();

    alerts.push(waiting);
    await vi.advanceTimersByTimeAsync(5100);

    expect(await screen.findByText("Emergency alerts that nobody has taken: 1")).toBeVisible();
    await waitFor(() => expect(bell.ring).toHaveBeenCalledTimes(1));
    await vi.advanceTimersByTimeAsync(5100);
    await waitFor(() => expect(vi.mocked(bell.ring).mock.calls.length).toBeGreaterThan(1));
  });

  it("does not ring when I'm not on duty", async () => {
    start([waiting]);
    await open("/");
    expect(await screen.findByText("Emergency alerts that nobody has taken: 1")).toBeVisible();
    expect(bell.ring).not.toHaveBeenCalled();
  });

  it("says when the sound is off and turns it on", async () => {
    duty = onDuty;
    isReady = false;
    start([waiting]);
    const user = await open("/");
    await user.click(await screen.findByRole("button", { name: "Turn on the sound" }));
    await waitFor(() => expect(screen.queryByText(/The sound is off/)).toBeNull());
  });

  it("is quiet for people without the right", async () => {
    const server = start([waiting], []);
    await open("/");
    await waitFor(() => expect(server.sent("GET /account/permissions")).toHaveLength(1));
    expect(server.sent("GET /admin/alerts")).toHaveLength(0);
  });

  it("warns when alerts can't be read", async () => {
    start([]).on("GET /admin/alerts", () => new Refusal(400, { code: "request.unknown" }));
    await open("/");
    expect(await screen.findByText(/New alerts can't be read now/)).toBeVisible();
  });
});

describe("the alerts page", () => {
  it("can be empty and says that nobody is on duty", async () => {
    start([]);
    await open("/alerts");
    expect(await screen.findByText("No alert is open.")).toBeVisible();
    expect(screen.getByText("No alert was closed yet.")).toBeVisible();
    expect(await screen.findByText(/Nobody is on duty/)).toBeVisible();
  });

  it("puts me on duty with sound and off again", async () => {
    const server = start([]);
    const user = await open("/alerts");
    await user.click(await screen.findByRole("button", { name: "Go on duty" }));
    await user.click(await screen.findByRole("button", { name: "Go off duty" }));
    expect(await screen.findByRole("button", { name: "Go on duty" })).toBeVisible();
    expect(bell.prepare).toHaveBeenCalled();
    expect(server.sent("POST /admin/duty/begin")[0]?.body).toEqual({ language: "en" });
  });

  it("starts practice and shows a refusal", async () => {
    const server = start([]);
    const user = await open("/alerts");
    await user.click(await screen.findByRole("button", { name: "Start a practice alert" }));
    expect(server.sent("POST /admin/alerts/practice")[0]?.body).toMatchObject({ language: "en" });
    server.on("POST /admin/alerts/practice", () => new Refusal(409, { code: "alerts.closed" }));
    await user.click(screen.getByRole("button", { name: "Start a practice alert" }));
    expect(await screen.findByText("This alert is closed already.")).toBeVisible();
  });

  it("shows who has an alert and how it ended", async () => {
    start([
      { ...waiting, id: "a2", source: "Crash", place: null, takenBy: "me", isPractice: true },
      { ...waiting, id: "a3", takenBy: "other" },
      { ...waiting, id: "a4", state: "Closed", takenBy: "me", result: "FalseAlarm" },
    ]);
    await open("/alerts");
    const crash = within(await screen.findByRole("article", { name: "Possible crash" }));
    expect(crash.getByText("Practice")).toBeVisible();
    expect(await crash.findByText("You have it")).toBeVisible();
    expect(crash.getByText("The place isn't known.")).toBeVisible();
    expect(screen.getByText("Another team member has it")).toBeVisible();
    expect(screen.getByText("False alarm")).toBeVisible();
  });
});

describe("one alert", () => {
  it("never offers to ring a phone that asked for help in secret", async () => {
    const secret = { ...waiting, source: "Secret" as const, takenBy: "me" };
    shown = { ...mine, alert: secret };
    start([secret]);
    const user = await open("/alerts");
    const card = within(await screen.findByRole("article", { name: "Secret help signal" }));
    expect(card.getByText("Don't ring")).toBeVisible();
    await user.click(card.getByRole("button", { name: "Open" }));
    const dialog = within(await screen.findByRole("dialog"));

    expect(await dialog.findByText(/Don't call this person/)).toBeVisible();
    expect(await dialog.findByRole("link", { name: /Call Mina/ })).toBeVisible();
    expect(dialog.queryByRole("link", { name: /Call the rider/ })).toBeNull();
  });

  it.each([
    [true, "Okay", null, /This is the customer\..*stood for a long time.*everything is okay/],
    [false, "NotOkay", null, /This is the rider\..*something is wrong/],
    [true, null, "2027-01-01T00:00:05Z", /Nobody answered/],
    [true, null, null, /hasn't shown the question/],
  ] as const)("says why a ride looked unusual, %s %s %s", async (isCustomer, answer, seenAt, words) => {
    const ride = { ...waiting, source: "Ride" as const };
    shown = {
      ...details,
      alert: ride,
      question: {
        reason: "LongStop",
        isCustomer,
        askedAt: waiting.raisedAt,
        seenAt,
        answer,
        answeredAt: null,
      },
    };
    start([ride]);
    const user = await open("/alerts");
    const card = within(await screen.findByRole("article", { name: "Unusual ride" }));
    await user.click(card.getByRole("button", { name: "Open" }));

    expect(await within(await screen.findByRole("dialog")).findByText(words)).toBeVisible();
  });

  it("hides the numbers until I take it", async () => {
    const server = start([waiting]);
    const { user, dialog } = await openAlert();
    expect(await dialog.findByText("8 metres")).toBeVisible();
    expect(dialog.getByRole("link", { name: "Open the place in a map" })).toHaveAttribute(
      "href",
      details.mapLink,
    );
    expect(dialog.queryByRole("link", { name: /Call/ })).toBeNull();

    await user.click(dialog.getByRole("button", { name: "Take this alert" }));

    expect(await dialog.findByRole("link", { name: "Call the rider, +8801000000002" })).toHaveAttribute(
      "href",
      "tel:+8801000000002",
    );
    expect(server.sent("POST /admin/alerts/take")[0]?.body).toEqual({ id: "a1", takesOver: false });
  });

  it("can be taken over from another member", async () => {
    shown = { ...details, alert: { ...waiting, takenBy: "other" }, place: null, mapLink: null };
    const server = start([waiting]);
    const { user, dialog } = await openAlert();
    await user.click(await dialog.findByRole("button", { name: "Take it over" }));
    expect(server.sent("POST /admin/alerts/take")[0]?.body).toEqual({ id: "a1", takesOver: true });
  });

  it("puts the place to read out first, with a copy and the time since it began", async () => {
    vi.spyOn(Date, "now").mockReturnValue(Date.parse("2027-01-01T01:02:08Z"));
    shown = mine;
    start([waiting]);
    const { user, dialog } = await openAlert();
    const write = vi.spyOn(navigator.clipboard, "writeText").mockResolvedValue();
    const spoken = "Invented Road, near Invented Tower. 23.75000, 90.39000";
    const first = within(await dialog.findByRole("region", { name: "Read this to 01000000001" }));
    expect(first.getByText(spoken)).toBeVisible();
    expect(dialog.getByRole("timer")).toHaveTextContent("Open for 1:02:03");
    await user.click(first.getByRole("button", { name: "Copy the place" }));
    expect(write).toHaveBeenCalledWith(spoken);
    expect(await first.findByRole("button", { name: "Copied" })).toBeVisible();
  });

  it("puts a contact whose message failed first and shows five decimals", async () => {
    shown = {
      ...mine,
      place: {
        latitude: 23.75,
        longitude: 90.39,
        accuracyMetres: 8,
        at: "2027-01-01T00:00:00Z",
        words: null,
      },
      contacts: [
        { id: "c1", name: "Mina", state: "Sent", number: "+8801000000003" },
        { id: "c2", name: "Rafi", state: "Failed", number: "+8801000000004" },
      ],
    };
    start([waiting]);
    const { dialog } = await openAlert();
    const calls = await dialog.findAllByRole("link", { name: /message (failed|sent)/ });

    expect(calls.map(({ textContent }) => textContent)).toEqual([
      "Call Rafi, +8801000000004 (message failed)",
      "Call Mina, +8801000000003 (message sent)",
    ]);
    expect(dialog.getByText("23.75000, 90.39000")).toBeVisible();
  });

  it("records each call and shows every step", async () => {
    shown = mine;
    const server = start([waiting]);
    const { user, dialog } = await openAlert();
    await user.click(await dialog.findByRole("link", { name: /Call the rider/ }));
    await user.click(dialog.getByRole("link", { name: "Call Mina, +8801000000003 (message sent)" }));
    await user.click(dialog.getByRole("link", { name: "Call the emergency line, 01000000001" }));

    expect(server.sent("POST /admin/alerts/call").map(({ body }) => body)).toEqual([
      { id: "a1", kind: "CalledRider" },
      { id: "a1", kind: "CalledContact", contactId: "c1" },
      { id: "a1", kind: "CalledEmergency" },
    ]);
    expect(dialog.getByText(/Everybody on duty was warned again/)).toBeVisible();
    expect(dialog.getByText(/You took the alert over/)).toBeVisible();
    expect(dialog.getByText(/Another team member called Mina/)).toBeVisible();
    expect(dialog.queryByRole("link", { name: /Rafi/ })).toBeNull();
  });

  it("never offers the real emergency number during practice", async () => {
    shown = { ...mine, alert: { ...mine.alert, isPractice: true } };
    const server = start([waiting]);
    const { user, dialog } = await openAlert();
    await user.click(
      await dialog.findByRole("button", { name: "Practise calling the emergency line, 01000000001" }),
    );
    expect(dialog.queryByRole("link", { name: "Call the emergency line, 01000000001" })).toBeNull();
    expect(server.sent("POST /admin/alerts/call")).toHaveLength(1);
  });

  it("is closed with a result, and a lost turn is explained", async () => {
    shown = mine;
    const server = start([waiting]);
    server.on("POST /admin/alerts/call", () => new Refusal(409, { code: "alerts.not_yours" }));
    const { user, dialog } = await openAlert();
    await user.click(await dialog.findByRole("link", { name: /Call the rider/ }));
    expect(await dialog.findByText("Take this alert first.")).toBeVisible();

    await user.selectOptions(dialog.getByLabelText("How it ended"), "PassedOn");
    await user.type(dialog.getByLabelText("Note"), "Ambulance came");
    await user.click(dialog.getByRole("button", { name: "Close the alert" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/alerts/close")[0]?.body).toEqual({
        id: "a1",
        result: "PassedOn",
        note: "Ambulance came",
      }),
    );
  });

  it("shows the note of a closed one without buttons", async () => {
    shown = {
      ...mine,
      alert: { ...mine.alert, state: "Closed", result: "Helped" },
      note: "All fine",
    };
    start([{ ...waiting, state: "Closed", result: "Helped" }]);
    const { dialog } = await openAlert();
    expect(await dialog.findByText("All fine")).toBeVisible();
    expect(dialog.queryByRole("button", { name: "Close the alert" })).toBeNull();
  });
});

describe("the bell", () => {
  it("rings only after the browser allowed it", async () => {
    vi.restoreAllMocks();
    const started: number[] = [];
    const part = { connect: vi.fn(), gain: { value: 0 }, frequency: { value: 0 }, stop: vi.fn() };
    vi.stubGlobal(
      "AudioContext",
      class {
        state = "suspended";
        currentTime = 1;
        destination = {};
        createGain = () => part;
        createOscillator = () => ({ ...part, start: (at: number) => started.push(at) });
        resume = async () => {
          this.state = "running";
        };
      },
    );
    const own = new Bell();
    expect(own.isReady).toBe(false);
    expect(own.ring()).toBe(false);
    expect(await own.prepare()).toBe(true);
    expect(own.ring()).toBe(true);
    expect(started).toEqual([1, 1.25, 1.5]);
  });
});
