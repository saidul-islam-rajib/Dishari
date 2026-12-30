import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { BankLine, CheckRoom, CompanyAccount, Payment, Payout, Refund } from "./money.ts";

const at = "2027-01-01T05:00:00Z";
const all = [
  "money.view",
  "money.approve",
  "refunds.give",
  "daily_check.close",
  "bank_list.manage",
  "company_account.change",
];

const start = (rights = all) => new FakeServer(rights);
const page = (...items: unknown[]) => ({ items, hasMore: false });
const rowOf = async (name: RegExp) => within(await screen.findByRole("row", { name }));
const dialog = async () => within(await screen.findByRole("dialog"));

describe("money today", () => {
  const room: CheckRoom = {
    money: {
      companyPaisa: 41_824_000,
      onTheWayPaisa: 50,
      owedPaisa: 1_000,
      promisedPaisa: 500,
      feesPaisa: -700,
    },
    isLow: true,
    days: [
      { day: "2027-01-01", payments: 12, differences: 0, checkedAt: at },
      { day: "2026-12-31", payments: 3, differences: 1, checkedAt: at },
    ],
    open: [
      {
        id: "d1",
        day: "2026-12-31",
        kind: "OtherAmount",
        reference: "R-1",
        bookPaisa: 20_000,
        otherPaisa: 20_001,
      },
    ],
  };

  it("shows every sum to the last paisa and warns when money runs low", async () => {
    start().on("GET /admin/daily-check", () => room);
    await open("/money");
    expect(await screen.findByText("Tk 4,18,240")).toBeVisible();
    expect(screen.getByText("Tk 0.50")).toBeVisible();
    expect(screen.getByText("Tk 15")).toBeVisible();
    expect(screen.getByText("−Tk 7")).toBeVisible();
    expect(screen.getByRole("alert")).toHaveTextContent("less money");
    const row = await rowOf(/R-1/);
    expect(row.getByText("Tk 200")).toBeVisible();
    expect(row.getByText("Tk 200.01")).toBeVisible();
    expect(screen.getByText("Differences: 1")).toBeVisible();
  });

  it("closes a difference only with a reason", async () => {
    let isOpen = true;
    const server = start()
      .on("GET /admin/daily-check", () => ({ ...room, isLow: false, open: isOpen ? room.open : [] }))
      .on("POST /admin/daily-check/close", ({ body }) => {
        if (!(body as { reason: string }).reason) {
          return new Refusal(400, { code: "request.required", field: "reason" });
        }
        isOpen = false;
        return room;
      });
    const user = await open("/money");
    await user.click(await screen.findByRole("button", { name: "Close the difference R-1" }));
    await user.click((await dialog()).getByRole("button", { name: "Close" }));
    expect((await dialog()).getByLabelText("Reason")).toBeInvalid();
    await user.type((await dialog()).getByLabelText("Reason"), "Mistake of the company");
    await user.click((await dialog()).getByRole("button", { name: "Close" }));
    expect(await screen.findByText("Everything agrees. No difference is open.")).toBeVisible();
    expect(server.sent("POST /admin/daily-check/close").at(-1)?.body).toEqual({
      id: "d1",
      reason: "Mistake of the company",
    });
  });

  it("offers nothing to change to somebody who may only look", async () => {
    start(["money.view"]).on("GET /admin/daily-check", () => ({ ...room, days: [] }));
    await open("/money");
    expect(await screen.findByText(/No day is checked yet/)).toBeVisible();
    expect(screen.queryByRole("button", { name: /Close the difference/ })).toBeNull();
  });
});

const payment = (more: Partial<Payment> = {}): Payment => ({
  kind: "trip",
  orderId: "order-0000-1111",
  personId: "person-aaaa-2222",
  paisa: 20_000,
  backPaisa: 700,
  isCash: false,
  way: "bkash",
  state: "Paid",
  at,
  ...more,
});

describe("payments", () => {
  it("can be found by state, order and person", async () => {
    const server = start().on("GET /admin/payments", () =>
      page(payment(), payment({ orderId: "cash", isCash: true, way: null, kind: "boat" })),
    );
    const user = await open("/payments");
    const row = await rowOf(/order-0000-1111/);
    expect(row.getByText("Trip")).toBeVisible();
    expect(row.getByText("Paid, bKash")).toBeVisible();
    expect(row.getByText("Tk 7 went back")).toBeVisible();
    expect((await rowOf(/boat/)).getByText("Paid, Cash")).toBeVisible();

    await user.selectOptions(screen.getByLabelText("State"), "Paid");
    await user.type(await screen.findByLabelText("Order number"), " abc ");
    await user.click(screen.getByRole("button", { name: "Search" }));
    await user.click(
      (await rowOf(/order-0000-1111/)).getByRole("button", { name: "Show only person aaa-2222" }),
    );
    await waitFor(() =>
      expect(Object.fromEntries(server.sent("GET /admin/payments").at(-1)?.query ?? [])).toEqual({
        state: "Paid",
        orderId: "abc",
        personId: "person-aaaa-2222",
      }),
    );
    await user.click(await screen.findByRole("button", { name: "Show everyone" }));
    expect(screen.queryByText("Only person aaa-2222")).toBeNull();
  });

  it.each([
    ["Sending", "Tk 50.50 is on its way back."],
    ["Approval", "Tk 50.50 waits until somebody else approves it."],
  ])("give money back in whole paisa and say what happens: %s", async (state, words) => {
    const server = start()
      .on("GET /admin/payments", () => page(payment()))
      .on("POST /admin/refunds", ({ body }) => ({ ...(body as object), state }));
    const user = await open("/payments");
    await user.click(await screen.findByRole("button", { name: /^Give money back for order/ }));
    expect((await dialog()).getByText("At most Tk 193.")).toBeVisible();
    await user.type((await dialog()).getByLabelText("Amount in taka"), "50.5");
    await user.type((await dialog()).getByLabelText("Reason"), "Long way");
    await user.click((await dialog()).getByRole("button", { name: "Give money back" }));
    expect(await screen.findByText(words)).toBeVisible();
    expect(server.sent("POST /admin/refunds")[0]?.body).toEqual({
      kind: "trip",
      orderId: "order-0000-1111",
      personId: "person-aaaa-2222",
      paisa: 5_050,
      reason: "Long way",
    });
  });

  it("show a wrong amount at its field", async () => {
    start()
      .on("GET /admin/payments", () => page(payment({ isCash: true })))
      .on("POST /admin/refunds", () => new Refusal(409, { code: "refunds.too_much", field: "paisa" }));
    const user = await open("/payments");
    await user.click(await screen.findByRole("button", { name: /^Give money back for order/ }));
    expect((await dialog()).getByText(/paid in cash/)).toBeVisible();
    await user.click((await dialog()).getByRole("button", { name: "Give money back" }));
    expect(await (await dialog()).findByText("This is more than the person paid.")).toBeVisible();
    expect((await dialog()).getByLabelText("Amount in taka")).toBeInvalid();
  });

  it("offer no refund when nothing is left or nothing was paid", async () => {
    start().on("GET /admin/payments", () =>
      page(payment({ backPaisa: 20_000 }), payment({ orderId: "x", state: "Open", backPaisa: 0 })),
    );
    await open("/payments");
    expect(await screen.findByText("Not paid yet", { selector: ".badge" })).toBeVisible();
    expect(screen.queryByRole("button", { name: /Give money back/ })).toBeNull();
  });
});

const refund = (more: Partial<Refund> = {}): Refund => ({
  id: "r1",
  kind: "trip",
  orderId: "order-1",
  personId: "person-1",
  paisa: 600_000,
  cause: "Decided",
  route: "Company",
  state: "Approval",
  reason: "Long way",
  askedBy: "other",
  madeAt: at,
  endedAt: null,
  ...more,
});

describe("refunds and payouts", () => {
  it("are approved by a second person and never by the one who asked", async () => {
    const server = start()
      .on("GET /admin/refunds", () =>
        page(refund(), refund({ id: "r2", paisa: 700_000, askedBy: "me", reason: null, cause: "PaidTwice" })),
      )
      .on("POST /admin/refunds/approve", () => ({}));
    const user = await open("/refunds");
    expect(await screen.findByText("Paid twice")).toBeVisible();
    expect(await screen.findByText("Somebody else has to approve this.")).toBeVisible();
    expect(screen.queryByRole("button", { name: "Approve Tk 7,000" })).toBeNull();
    await user.click(screen.getByRole("button", { name: "Approve Tk 6,000" }));
    await user.click((await dialog()).getByRole("button", { name: "Approve" }));
    await waitFor(() => expect(server.sent("POST /admin/refunds/approve")[0]?.body).toEqual({ id: "r1" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  });

  it("show why an approval failed", async () => {
    start()
      .on("GET /admin/refunds", () => page(refund()))
      .on("POST /admin/refunds/approve", () => new Refusal(409, { code: "refunds.already_decided" }));
    const user = await open("/refunds");
    await user.click(await screen.findByRole("button", { name: "Approve Tk 6,000" }));
    await user.click((await dialog()).getByRole("button", { name: "Approve" }));
    expect(await screen.findByText("Somebody has already decided about this refund.")).toBeVisible();
  });

  const payout: Payout = {
    id: "p1",
    accountId: "rider-1",
    paisa: 600_000,
    state: "Approval",
    isAsked: true,
    way: "nagad",
    lastDigits: "5678",
    madeAt: at,
    endedAt: null,
  };

  it("show where a payout goes and can stop it with a reason", async () => {
    const server = start()
      .on("GET /admin/payouts", () =>
        page(payout, { ...payout, id: "p2", state: "Sent", isAsked: false, way: null }),
      )
      .on("POST /admin/payouts/stop", () => ({}));
    const user = await open("/payouts");
    expect(await screen.findByText("Nagad, ends with 5678")).toBeVisible();
    expect(screen.getByText("Daily payout")).toBeVisible();
    await user.click(await screen.findByRole("button", { name: "Stop Tk 6,000" }));
    await user.type((await dialog()).getByLabelText("Reason"), "Stolen account");
    await user.click((await dialog()).getByRole("button", { name: "Stop" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/payouts/stop")[0]?.body).toEqual({
        id: "p1",
        reason: "Stolen account",
      }),
    );
    await user.selectOptions(screen.getByLabelText("State"), "Sent");
    await waitFor(() => expect(server.sent("GET /admin/payouts").at(-1)?.query.get("state")).toBe("Sent"));
  });

  it("offer no buttons without the right", async () => {
    start(["money.view"]).on("GET /admin/payouts", () => page(payout));
    await open("/payouts");
    expect(await screen.findByText("Tk 6,000")).toBeVisible();
    expect(screen.queryByRole("button", { name: /Approve|Stop/ })).toBeNull();
  });
});

describe("the company account", () => {
  const account: CompanyAccount = {
    id: "c1",
    state: "Asked",
    holder: "Team Sober",
    bank: "City Bank",
    branch: "Gulshan",
    lastDigits: "7891",
    askedBy: "other",
    askedAt: at,
  };

  it("is added by one person and approved by another", async () => {
    let accounts: CompanyAccount[] = [];
    const server = start()
      .on("GET /admin/company", () => ({ isReady: false, hasPaymentCompany: true, accounts }))
      .on("POST /admin/company", () => {
        accounts = [{ ...account, askedBy: "me" }];
      })
      .on("POST /admin/company/approve", () => ({}));
    const user = await open("/company-account");
    expect(await screen.findByText("No account was added yet.")).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Add an account" }));
    const form = await dialog();
    for (const [label, value] of [
      ["Name on the account", "Team Sober"],
      ["Bank", "City Bank"],
      ["Branch", "Gulshan"],
      ["Account number", "1234567891"],
      ["Reason", "First account"],
    ] as const) {
      await user.type(form.getByLabelText(label), value);
    }
    await user.click(form.getByRole("button", { name: "Send for approval" }));
    expect(await screen.findByText("Somebody else has to approve this.")).toBeVisible();
    expect(server.sent("POST /admin/company")[0]?.body).toEqual({
      holder: "Team Sober",
      bank: "City Bank",
      branch: "Gulshan",
      number: "1234567891",
      reason: "First account",
    });
  });

  it("is approved after a look at the paper, or refused with a reason", async () => {
    const server = start()
      .on("GET /admin/company", () => ({ isReady: true, hasPaymentCompany: true, accounts: [account] }))
      .on("POST /admin/company/approve", () => ({}))
      .on("POST /admin/company/refuse", () => ({}));
    const user = await open("/company-account");
    expect(await screen.findByText(/The account works/)).toBeVisible();
    await user.click(await screen.findByRole("button", { name: "Approve City Bank, ends with 7891" }));
    expect((await dialog()).getByText(/We then send Tk 1/)).toBeVisible();
    await user.click((await dialog()).getByRole("button", { name: "Approve" }));
    await waitFor(() => expect(server.sent("POST /admin/company/approve")[0]?.body).toEqual({ id: "c1" }));
    await user.click(screen.getByRole("button", { name: "Refuse City Bank, ends with 7891" }));
    await user.type((await dialog()).getByLabelText("Reason"), "Wrong name");
    await user.click((await dialog()).getByRole("button", { name: "Refuse" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/company/refuse")[0]?.body).toEqual({ id: "c1", reason: "Wrong name" }),
    );
  });

  it("says when no payment company is connected", async () => {
    start(["money.view"]).on("GET /admin/company", () => ({
      isReady: false,
      hasPaymentCompany: false,
      accounts: [],
    }));
    await open("/company-account");
    expect(await screen.findByText(/No payment company is connected yet/)).toBeVisible();
    expect(screen.queryByRole("button", { name: "Add an account" })).toBeNull();
  });
});

describe("the bank list", () => {
  const line = (more: Partial<BankLine> = {}): BankLine => ({
    id: "l1",
    bankNumber: "B-1",
    day: "2026-12-30",
    text: "NPSB RAHIM",
    paisa: 50_000,
    state: "Open",
    ...more,
  });

  it("takes a file and says what was found", async () => {
    const file = new File(["Date,Reference"], "list.csv", { type: "text/csv" });
    vi.spyOn(FormData.prototype, "get").mockImplementation((name) => (name === "content" ? file : null));
    const server = start()
      .on("GET /admin/bank-lines", () => page())
      .on("POST /admin/bank-lines", () => ({ added: 4, known: 1, matched: 3, open: 2 }));
    const user = await open("/bank-list");
    expect(await screen.findByText("No line fits.")).toBeVisible();
    await user.upload(screen.getByLabelText("File from the bank"), file);
    await user.click(screen.getByRole("button", { name: "Add the list" }));
    expect(
      await screen.findByText("New lines: 4. Known before: 1. Found their payment: 3. Still open: 2."),
    ).toBeVisible();
    expect(server.sent("POST /admin/bank-lines")[0]?.body).toEqual({
      name: "list.csv",
      content: "Date,Reference",
    });
  });

  it.each([
    ["payment", { reference: "DSHAAAA", reason: "Typed wrong" }, "match"],
    ["OwnMoney", { use: "OwnMoney", reason: "Typed wrong" }, "book"],
    ["BankCharge", { use: "BankCharge", reason: "Typed wrong" }, "book"],
    ["aside", { reason: "Typed wrong" }, "set-aside"],
  ])("sorts a line as %s", async (use, body, path) => {
    const server = start()
      .on("GET /admin/bank-lines", () => page(line()))
      .on(`POST /admin/bank-lines/${path}`, () => ({}));
    const user = await open("/bank-list");
    await user.click(await screen.findByRole("button", { name: "Sort line B-1" }));
    const shown = await dialog();
    await user.selectOptions(shown.getByLabelText("What is it?"), use);
    if (use === "payment") {
      await user.type(shown.getByLabelText("Code of the payment"), "DSHAAAA");
    }
    await user.type(shown.getByLabelText("Reason"), "Typed wrong");
    await user.click(shown.getByRole("button", { name: "Sort this line" }));
    await waitFor(() =>
      expect(server.sent(`POST /admin/bank-lines/${path}`)[0]?.body).toEqual({ id: "l1", ...body }),
    );
  });

  it("offers only refunds by hand with the same amount for money that went out", async () => {
    const server = start()
      .on("GET /admin/bank-lines", () =>
        page(
          line({ paisa: -50_000, state: "SetAside" }),
          line({ id: "l2", bankNumber: "B-2", state: "Used" }),
        ),
      )
      .on("GET /admin/refunds", () =>
        page(
          refund({ id: "fits", route: "ByHand", state: "Sending", paisa: 50_000, orderId: "order-55555555" }),
          refund({ id: "other", route: "ByHand", state: "Sending", paisa: 49_900 }),
          refund({ id: "company", state: "Sending", paisa: 50_000 }),
        ),
      )
      .on("POST /admin/bank-lines/match-refund", () => ({}));
    const user = await open("/bank-list");
    await user.click(await screen.findByRole("button", { name: "Sort line B-1" }));
    expect(screen.queryByRole("button", { name: "Sort line B-2" })).toBeNull();
    const choice = await (await dialog()).findByRole("radio");
    expect(choice).toHaveAccessibleName("Tk 500 for order 55555555");
    await user.click(choice);
    await user.click((await dialog()).getByRole("button", { name: "Sort this line" }));
    await waitFor(() =>
      expect(server.sent("POST /admin/bank-lines/match-refund")[0]?.body).toEqual({
        id: "l1",
        refundId: "fits",
      }),
    );
  });

  it("says when no refund has the amount", async () => {
    start()
      .on("GET /admin/bank-lines", () => page(line({ paisa: -1 })))
      .on("GET /admin/refunds", () => page());
    const user = await open("/bank-list");
    await user.click(await screen.findByRole("button", { name: "Sort line B-1" }));
    expect(await (await dialog()).findByText("No refund by hand has this amount.")).toBeVisible();
  });
});

describe("the pretend payment", () => {
  it.each([
    ["Pay", "Paid. Go back to the app.", "Pay"],
    ["Refuse", "Refused. Go back to the app.", "Refuse"],
  ])("plays the answer: %s", async (button, words, deed) => {
    const server = start([])
      .on("GET /pretend/n1", () => ({ paisa: 12_050, way: "card", isOpen: true }))
      .on("POST /pretend/n1", () => undefined);
    const user = await open("/pretend-payment/n1");
    expect(await screen.findByText("Pay Tk 120.50 with Card")).toBeVisible();
    await user.click(screen.getByRole("button", { name: button }));
    expect(await screen.findByText(words)).toBeVisible();
    expect(server.sent("POST /pretend/n1")[0]?.body).toEqual({ deed });
  });

  it("says when it is over and when it fails", async () => {
    start([])
      .on("GET /pretend/n1", () => ({ paisa: 1, way: "card", isOpen: false }))
      .on("GET /pretend/n2", () => ({ paisa: 1, way: "card", isOpen: true }));
    await open("/pretend-payment/n1");
    expect(await screen.findByText(/already ended/)).toBeVisible();
    const user = await open("/pretend-payment/n2");
    await user.click(await screen.findByRole("button", { name: "Pay" }));
    expect(await screen.findByRole("alert")).toBeVisible();
  });
});
