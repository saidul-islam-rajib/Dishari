import { screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { TicketForTeam, TicketMember, TicketRow } from "./tickets.ts";

const at = "2027-01-01T04:00:00Z";

const waiting: TicketRow = {
  id: "t1",
  number: 1001,
  kind: "Danger",
  state: "Open",
  inCharge: "me",
  wantsCall: true,
  openedAt: at,
  changedAt: at,
  answerBy: "2027-01-01T12:00:00Z",
  isLate: true,
  isSerious: false,
  tripId: null,
  complaint: null,
  isSecondLook: false,
};

const rows: TicketRow[] = [
  waiting,
  { ...waiting, id: "t2", number: 1002, kind: "App", inCharge: "other", wantsCall: false, isLate: false },
  { ...waiting, id: "t3", number: 1003, kind: "Hurt", inCharge: null },
  { ...waiting, id: "t4", number: 1004, state: "Answered", inCharge: "gone", answerBy: null, isLate: false },
  { ...waiting, id: "t5", number: 1005, state: "Closed", answerBy: null, isLate: false },
];

const members: TicketMember[] = [
  { accountId: "me", name: "Amina", open: 1, isOnDuty: true, isSenior: false },
  { accountId: "other", name: "Mina", open: 3, isOnDuty: true, isSenior: true },
  { accountId: "new", name: null, open: 0, isOnDuty: false, isSenior: false },
];

const own: TicketForTeam = {
  ticket: waiting,
  phoneNumber: "+8801000000002",
  messages: [
    { id: "m1", isFromTeam: false, name: null, text: "The hole is repaired.", at },
    { id: "m2", isFromTeam: true, name: "Mina", text: "Thank you.", at },
    { id: "m3", isFromTeam: true, name: null, text: "We look at it.", at },
  ],
  ride: null,
  steps: [
    { kind: "Given", by: "other", to: "me", isByRider: false, at: "2027-01-01T05:00:00Z" },
    { kind: "PassedOnLate", by: null, to: null, isByRider: false, at: "2027-01-01T06:00:00Z" },
    { kind: "OpenedAgain", by: null, to: null, isByRider: true, at: "2027-01-01T07:00:00Z" },
  ],
};

let shown: TicketForTeam;
let team: TicketMember[];

const start = (tickets = rows, permissions = ["support_tickets.answer"]) => {
  const server = new FakeServer(permissions)
    .on("GET /settings", () => ({ "tickets.look_seconds": "5" }))
    .on("GET /admin/tickets", () => tickets)
    .on("GET /admin/tickets/members", () => team);

  for (const { id } of rows) {
    server.on(`GET /admin/tickets/${id}`, () => shown);
  }

  for (const step of ["answer", "call", "give", "close", "name"]) {
    server.on(`POST /admin/tickets/${step}`, () => shown);
  }

  return server;
};

const openTicket = async (name = "No. 1001, Hole or warning") => {
  const user = await open("/tickets");
  const card = within(await screen.findByRole("article", { name }));
  await user.click(card.getByRole("button", { name: "Open" }));
  const dialog = within(await screen.findByRole("dialog"));
  await dialog.findByRole("heading", { name: "Messages" });
  return { user, dialog };
};

const refusal = (code: string, field = "id") => new Refusal(409, { code, field });

beforeEach(() => {
  shown = own;
  team = members;
});

afterEach(() => vi.useRealTimers());

describe("the list of questions", () => {
  it("can be empty", async () => {
    start([]);
    await open("/tickets");
    expect(await screen.findByText("No rider is waiting for an answer.")).toBeVisible();
    expect(screen.getByText("No answered questions.")).toBeVisible();
    expect(screen.getByText("No solved questions.")).toBeVisible();
  });

  it("shows who is in charge, what is late and who wants a call", async () => {
    start();
    await open("/tickets");
    const card = async (name: string) => within(await screen.findByRole("article", { name }));
    const mine = await card("No. 1001, Hole or warning");
    expect(await mine.findByText("You")).toBeVisible();
    expect(mine.getByText("Late")).toBeVisible();
    expect(mine.getByText("Wants a call")).toBeVisible();
    const others = await card("No. 1002, The app");
    expect(await others.findByText("Mina")).toBeVisible();
    expect(others.queryByText("Late")).toBeNull();
    expect((await card("No. 1003, I am hurt")).getByText("Nobody in charge")).toBeVisible();
    const answered = await card("No. 1004, Hole or warning");
    expect(answered.getByText("Another team member")).toBeVisible();
    expect(answered.queryByText(/Answer before/)).toBeNull();
  });

  it("can show only my own questions", async () => {
    start();
    const user = await open("/tickets");
    await screen.findByRole("article", { name: "No. 1002, The app" });
    await user.selectOptions(screen.getByLabelText("Show"), "Questions I am in charge of");
    expect(screen.queryByRole("article", { name: "No. 1002, The app" })).toBeNull();
    expect(screen.getByRole("article", { name: "No. 1001, Hole or warning" })).toBeVisible();
    expect(screen.getByRole("article", { name: "No. 1005, Hole or warning" })).toBeVisible();
  });

  it("shows a new question within seconds", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const tickets: TicketRow[] = [];
    start(tickets);
    await open("/tickets");
    await screen.findByText("No rider is waiting for an answer.");
    tickets.push(waiting);
    await vi.advanceTimersByTimeAsync(5100);
    expect(await screen.findByRole("article", { name: "No. 1001, Hole or warning" })).toBeVisible();
  });

  it("is closed without the right", async () => {
    start(rows, []);
    await open("/tickets");
    expect(await screen.findByText("You can't open this page")).toBeVisible();
  });
});

describe("my question", () => {
  it("shows the talk and what happened", async () => {
    start();
    const { dialog } = await openTicket();
    expect(
      within(dialog.getByRole("article", { name: "Rider" })).getByText("The hole is repaired."),
    ).toBeVisible();
    expect(within(dialog.getByRole("article", { name: "Mina" })).getByText("Thank you.")).toBeVisible();
    expect(dialog.getByRole("article", { name: "Another team member" })).toBeVisible();
    expect(dialog.getByText(/Mina gave it to You\./)).toBeVisible();
    expect(dialog.getByText(/so it went to Nobody in charge/)).toBeVisible();
    expect(dialog.getByText(/Rider opened it again/)).toBeVisible();
    expect(dialog.queryByRole("button", { name: "Take this question" })).toBeNull();
  });

  it("is answered with a new message id each time", async () => {
    const server = start();
    const { user, dialog } = await openTicket();

    for (const text of ["First", "Second"]) {
      await waitFor(() => expect(dialog.getByRole("textbox", { name: "Your answer" })).toHaveValue(""));
      await user.type(dialog.getByRole("textbox", { name: "Your answer" }), text);
      await user.click(dialog.getByRole("button", { name: "Send the answer" }));
    }

    await waitFor(() => expect(server.sent("POST /admin/tickets/answer")).toHaveLength(2));
    const sent = server.sent("POST /admin/tickets/answer").map(({ body }) => body as Record<string, string>);
    expect(sent.map(({ id, text }) => [id, text])).toEqual([
      ["t1", "First"],
      ["t1", "Second"],
    ]);
    expect(new Set(sent.map(({ messageId }) => messageId)).size).toBe(2);
  });

  it("keeps the text and the message id when sending fails", async () => {
    const server = start().on("POST /admin/tickets/answer", () => refusal("tickets.name_needed", "name"));
    const { user, dialog } = await openTicket();
    await user.type(dialog.getByRole("textbox", { name: "Your answer" }), "Hello");
    await user.click(dialog.getByRole("button", { name: "Send the answer" }));
    expect(await dialog.findByText("Choose the name that riders see before you answer.")).toBeVisible();
    expect(dialog.getByRole("textbox", { name: "Your answer" })).toHaveValue("Hello");
    await user.click(dialog.getByRole("button", { name: "Send the answer" }));
    await waitFor(() => expect(server.sent("POST /admin/tickets/answer")).toHaveLength(2));
    const [first, second] = server.sent("POST /admin/tickets/answer");
    expect(second?.body).toEqual(first?.body);
  });

  it("notes a call", async () => {
    const server = start();
    const { user, dialog } = await openTicket();
    const link = dialog.getByRole("link", { name: /\+8801000000002/ });
    expect(link).toHaveAttribute("href", "tel:+8801000000002");
    await user.click(link);
    await waitFor(() => expect(server.sent("POST /admin/tickets/call")[0]?.body).toEqual({ id: "t1" }));
  });

  it("is marked as solved, and a refusal is shown", async () => {
    const server = start();
    const { user, dialog } = await openTicket();
    await user.click(dialog.getByRole("button", { name: "This is solved" }));
    await waitFor(() => expect(server.sent("POST /admin/tickets/close")[0]?.body).toEqual({ id: "t1" }));
    server.on("POST /admin/tickets/close", () => refusal("tickets.closed"));
    await user.click(dialog.getByRole("button", { name: "This is solved" }));
    expect(await dialog.findByText("This ticket is closed. Start a new one.")).toBeVisible();
  });

  it("is given to somebody else", async () => {
    const server = start();
    const { user, dialog } = await openTicket();
    const list = await dialog.findByLabelText("New person in charge");
    await waitFor(() =>
      expect(
        within(list)
          .getAllByRole("option")
          .map(({ textContent }) => textContent),
      ).toEqual(["Mina, on duty, open questions: 3", "Member without a name, open questions: 0"]),
    );
    await user.selectOptions(list, "new");
    await user.click(dialog.getByRole("button", { name: "Give it to somebody else" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/tickets/give")[0]?.body).toEqual({ id: "t1", to: "new" }),
    );
  });
});

describe("a question of somebody else", () => {
  it("hides the answer and the call until I take it", async () => {
    shown = { ...own, phoneNumber: null, ticket: { ...waiting, id: "t2", inCharge: "other" }, steps: [] };
    const server = start();
    const { user, dialog } = await openTicket("No. 1002, The app");
    expect(dialog.queryByLabelText("Your answer")).toBeNull();
    expect(dialog.queryByRole("link")).toBeNull();
    expect(dialog.queryByRole("heading", { name: "What happened" })).toBeNull();
    await user.click(dialog.getByRole("button", { name: "Take this question" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/tickets/give")[0]?.body).toEqual({ id: "t2", to: "me" }),
    );
  });

  it("can only be read once it is solved", async () => {
    shown = {
      ...own,
      phoneNumber: null,
      ticket: { ...waiting, id: "t5", state: "Closed", inCharge: null, answerBy: null },
    };
    start();
    const { dialog } = await openTicket("No. 1005, Hole or warning");
    expect(dialog.getByText("Nobody in charge")).toBeVisible();
    for (const name of ["Take this question", "This is solved", "Give it to somebody else"]) {
      expect(dialog.queryByRole("button", { name })).toBeNull();
    }
  });
});

describe("my name for riders", () => {
  it("is asked for when it is missing", async () => {
    team = [{ ...members[0], name: null } as TicketMember];
    const server = start([]);
    const user = await open("/tickets");
    expect(await screen.findByText(/Riders don't see a name for you yet/)).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Your name for riders" }));
    await user.type(screen.getByRole("textbox", { name: "Your name for riders" }), "Amina");
    await user.click(screen.getByRole("button", { name: "Save the name" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(server.sent("POST /admin/tickets/name")[0]?.body).toEqual({ name: "Amina" });
  });

  it("can be changed or left as it is", async () => {
    start([]);
    const user = await open("/tickets");
    await screen.findByText("No answered questions.");
    await waitFor(() => expect(screen.queryByText(/Riders don't see a name/)).toBeNull());
    await user.click(screen.getByRole("button", { name: "Your name for riders" }));
    expect(screen.getByRole("textbox", { name: "Your name for riders" })).toHaveValue("Amina");
    await user.click(screen.getByRole("button", { name: "Cancel" }));
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("shows the ride of a complaint to the member in charge", async () => {
    const complaint = {
      ...waiting,
      kind: "Ride" as const,
      tripId: "r1",
      complaint: "wrong_drop_off",
      isSerious: true,
      isSecondLook: true,
    };
    shown = {
      ...own,
      ticket: complaint,
      ride: {
        isRider: false,
        bookedAt: at,
        arrivedAt: at,
        startedAt: at,
        endedAt: null,
        booked: [
          { latitude: 10.05, longitude: 10.05, name: "Invented gate" },
          { latitude: 10.07, longitude: 10.08, name: null },
        ],
        left: { latitude: 10.06, longitude: 10.08, name: null },
        leftMetresAway: 1112,
        bookedMetres: 5000,
        drivenMetres: 4100,
        price: [{ kind: "Start", paisa: 5000 }],
        totalPaisa: 12000,
        toPayPaisa: 14000,
        customerSaysPaid: true,
        riderSaysPaid: false,
      },
    };
    start([complaint]);
    const { dialog } = await openTicket("No. 1001, Wrong drop-off place");

    expect(screen.getByText("Goes first")).toBeInTheDocument();
    expect(screen.getByText("Second look")).toBeInTheDocument();
    expect(dialog.getByText("Invented gate → 10.07000, 10.08000")).toBeInTheDocument();
    expect(dialog.getByText(/1112 m from the booked place/)).toBeInTheDocument();
    expect(dialog.getByText("Customer says: Yes. Rider says: No.")).toBeInTheDocument();
    expect(dialog.queryByText("Ended")).not.toBeInTheDocument();
  });

  it("says openly that the ride can't be loaded", async () => {
    const complaint = { ...waiting, kind: "Ride" as const, tripId: "r1", complaint: "rude" };
    shown = { ...own, ticket: complaint };
    start([complaint]);
    const { dialog } = await openTicket("No. 1001, The person was rude");

    expect(dialog.getByText(/can't be loaded now/)).toBeInTheDocument();
  });
});
