import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { ReportFile } from "@/features/reviews/reviews.ts";
import { danger, startWithDangers } from "@/testing/dangers.ts";
import { open, Refusal } from "@/testing/server.tsx";
import { looksAfter, type RoadLetter, type RoadOffice, type SeriousHole } from "./letters.ts";

const rights = ["dangers.view", "dangers.change", "reports.review"];
const office: RoadOffice = {
  id: "o",
  kind: "RoadOffice",
  office: "Invented road office",
  roads: [" invented road "],
};
const letter: RoadLetter = {
  id: "l",
  office: "Older office",
  holes: ["b"],
  sentAt: "2027-01-03T06:00:00Z",
};
const named: SeriousHole = { hole: danger("a"), road: "Invented Road", lastLetter: null };
const unnamed: SeriousHole = {
  hole: danger("b", { details: { place: { latitude: 23.9, longitude: 90.5 } } }),
  road: null,
  lastLetter: letter,
};
const picture: ReportFile = { id: "p", kind: "Picture", state: "Checked", refusal: null, hidden: false };

const start = (holes = [named, unnamed], permissions = rights, offices = [office]) =>
  startWithDangers([], permissions)
    .on("GET /admin/road-letters/holes", () => ({ items: holes, hasMore: false }))
    .on("GET /admin/road-letters", () => ({ items: [letter], hasMore: false }))
    .on("GET /numbers", () => [...offices, { ...office, id: "h", kind: "Hospital", office: "Hospital" }])
    .on("GET /settings", () => ({ "emergency.map_link": "https://map.test/{latitude},{longitude}" }))
    .on("GET /admin/holes/a/files", () => [
      { ...picture, id: "v", kind: "Video" },
      { ...picture, id: "h", hidden: true },
      { ...picture, id: "r", state: "Received" },
      picture,
    ])
    .on("GET /admin/holes/b/files", () => [])
    .on("GET /admin/uploads/p/file", () => new Response("picture"))
    .on("POST /admin/road-letters", () => letter);

const findHoles = async () =>
  within(await screen.findByRole("region", { name: "Serious holes" })).findAllByRole("row");

describe("letters to road offices", () => {
  beforeEach(() => {
    vi.stubGlobal("print", vi.fn());
  });

  it("show the office of a road, a road without one, and the last letter", async () => {
    start();
    await open("/road-letters");
    const [, first, second] = await findHoles();

    expect(first).toHaveTextContent(/Invented Road.*8.*Invented road office.*Not sent yet/);
    expect(second).toHaveTextContent(/Road without a name.*No office for this road.*To Older office/);
    const sent = await screen.findByRole("region", { name: "Letters sent" });
    expect(within(sent).getAllByRole("row")[1]).toHaveTextContent(/3 January.*Older office.*1/);
    expect(screen.queryByRole("button", { name: "Write the letter" })).toBeNull();
  });

  it("carry place, size and picture, are printed, and are noted once sent", async () => {
    const server = start();
    const user = await open("/road-letters");
    await findHoles();
    const [first, second] = screen.getAllByRole("checkbox", { name: /^Put in the letter/ });
    await user.click(first as HTMLElement);
    await user.click(second as HTMLElement);
    await user.click(second as HTMLElement);
    await user.click(screen.getByRole("button", { name: "Write the letter" }));

    const paper = within(await screen.findByRole("article", { name: "Dangerous holes to repair: 1" }));
    expect(paper.getByText("To: Invented road office")).toBeVisible();
    expect(paper.getByText(/^From: Team Sober/)).toBeVisible();
    expect(await paper.findByRole("img", { name: "Picture of hole 1" })).toBeVisible();
    expect(await paper.findByRole("link", { name: "Place on the map" })).toHaveAttribute(
      "href",
      "https://map.test/23.8,90.4",
    );
    expect(screen.queryByText(/earlier letter: |not listed/)).toBeNull();
    await user.clear(screen.getByLabelText("First words"));
    await user.type(screen.getByLabelText("First words"), "Invented greeting");
    expect(paper.getByText("Invented greeting")).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Print or save as PDF" }));
    expect(window.print).toHaveBeenCalledOnce();

    await user.click(screen.getByRole("button", { name: "It was sent" }));
    const dialog = within(screen.getByRole("dialog"));
    await user.type(dialog.getByLabelText("Reason"), "Sent by mail");
    await user.click(dialog.getByRole("button", { name: "It was sent" }));

    await waitFor(() =>
      expect(server.sent("POST /admin/road-letters")[0]?.body).toMatchObject({
        office: "Invented road office",
        holes: ["a"],
        reason: "Sent by mail",
      }),
    );
    expect(await screen.findByRole("region", { name: "Letters sent" })).toBeVisible();
    expect(screen.queryByRole("button", { name: "Write the letter" })).toBeNull();
  });

  it("warn about a hole of another road, without a picture, or in an earlier letter", async () => {
    start();
    const user = await open("/road-letters");
    await findHoles();
    for (const box of screen.getAllByRole("checkbox", { name: /^Put in the letter/ })) {
      await user.click(box);
    }
    expect(screen.getByText("Holes in the letter: 2")).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Write the letter" }));

    expect(await screen.findByText("There is no picture of this hole.")).toBeVisible();
    expect(screen.getByText("Holes that were in an earlier letter: 1")).toBeVisible();
    expect(screen.getByText(/not listed for this office: 1$/)).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Back to the holes" }));
    expect(await screen.findByText("Holes in the letter: 2")).toBeVisible();
  });

  it("need an office name, and show why a letter was not noted", async () => {
    start([named], rights, []).on(
      "POST /admin/road-letters",
      () => new Refusal(404, { code: "road_letters.unknown_hole" }),
    );
    const user = await open("/road-letters");
    await findHoles();
    await user.click(screen.getByRole("checkbox", { name: /^Put in the letter/ }));
    await user.click(screen.getByRole("button", { name: "Write the letter" }));
    expect(await screen.findByRole("button", { name: "Print or save as PDF" })).toBeDisabled();
    expect(screen.queryByRole("button", { name: "It was sent" })).toBeNull();

    await user.type(screen.getByLabelText("Road office"), "Written office");
    await user.click(await screen.findByRole("button", { name: "It was sent" }));
    const dialog = within(screen.getByRole("dialog"));
    await user.type(dialog.getByLabelText("Reason"), "Sent");
    await user.click(dialog.getByRole("button", { name: "It was sent" }));
    expect(await dialog.findByText(/One of these holes is no longer known/)).toBeVisible();
  });

  it("have no pictures and cannot be noted without the rights", async () => {
    const server = start([named], ["dangers.view"]);
    const user = await open("/road-letters");
    await findHoles();
    await user.click(screen.getByRole("checkbox", { name: /^Put in the letter/ }));
    await user.click(screen.getByRole("button", { name: "Write the letter" }));

    expect(await screen.findByText(/You need the right to review reports/)).toBeVisible();
    expect(screen.queryByRole("button", { name: "It was sent" })).toBeNull();
    expect(server.sent("GET /admin/holes/a/files")).toHaveLength(0);
  });

  it("know an office by its road, whatever the case", () => {
    expect(looksAfter(office, "INVENTED ROAD")).toBe(true);
    expect(looksAfter(office, "Other road")).toBe(false);
    expect(looksAfter(office, null)).toBe(false);
  });
});
