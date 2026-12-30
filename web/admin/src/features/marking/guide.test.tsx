import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import type { GuideGroup, GuideKind, PictureGuide } from "./guide.ts";

const kind = (key: string, name: string, group: GuideGroup, word: GuideKind["word"] = null): GuideKind => ({
  key,
  group,
  names: { en: { name } },
  texts: { en: { about: `About ${key}.` } },
  word,
});
const level = (key: string, name: string, fromDepthMm: number, fromWidthMm: number) => ({
  key,
  texts: { en: { name } },
  fromDepthMm,
  fromWidthMm,
});

const known = (examples: PictureGuide["examples"] = []): PictureGuide => ({
  guide: {
    sources: [{ key: "rhd", link: "https://example.org/manual.pdf", texts: { en: { name: "Road manual" } } }],
    sizes: {
      source: "rhd",
      levels: [
        level("minor", "Minor", 0, 0),
        level("moderate", "Moderate", 50, 300),
        level("severe", "Severe", 100, 500),
      ],
    },
    kinds: [
      kind("pothole", "Pothole", "Danger", { source: "rhd", text: "Pothole" }),
      kind("bricks", "Bricks", "Danger"),
      kind("oil", "Oil", "Lookalike"),
      kind("thin_crack", "Thin crack", "Ignored"),
    ],
  },
  examples,
});

function start(permissions: string[], examples: PictureGuide["examples"] = []) {
  let shown = examples;
  return new FakeServer(permissions)
    .on("GET /admin/training/guide", () => known(shown))
    .on("GET /admin/training/guide/p1/file", () => new Response("a"))
    .on("PUT /admin/training/guide/examples", () => {
      shown = [];
      return undefined;
    });
}

describe("the picture guide", () => {
  it("shows what to mark, what to leave out, the official words and the sizes", async () => {
    start(["pictures.mark"], [{ kind: "thin_crack", pictureId: "p1" }]);
    await open("/picture-guide");
    const pothole = await screen.findByRole("region", { name: "Pothole" });
    expect(pothole).toHaveTextContent("About pothole.");
    expect(pothole).toHaveTextContent("Official word: Pothole");
    expect(pothole).toHaveTextContent("No example picture yet.");
    expect(screen.getByRole("region", { name: "Bricks" })).toHaveTextContent("This is our own word.");
    expect(screen.getByRole("region", { name: "Oil" })).not.toHaveTextContent("own word");
    expect(await screen.findByRole("img", { name: "Example 1 of Thin crack" })).toBeVisible();
    expect(screen.queryByRole("button", { name: "Remove from the guide" })).toBeNull();
    const rows = within(screen.getByRole("region", { name: "Level" })).getAllByRole("row");
    expect(rows.slice(1).map((row) => row.textContent)).toEqual([
      "MinorUnder 50 mmUnder 300 mm",
      "Moderate50 to 100 mm300 to 500 mm",
      "Severe100 mm or more500 mm or more",
    ]);
    expect(screen.getByRole("link", { name: /Road manual/ })).toHaveAttribute(
      "href",
      "https://example.org/manual.pdf",
    );
  });

  it("lets a senior member remove an example", async () => {
    const server = start(["pictures.mark", "pictures.settle"], [{ kind: "thin_crack", pictureId: "p1" }]);
    const user = await open("/picture-guide");
    await user.click(await screen.findByRole("button", { name: "Remove from the guide" }));
    await waitFor(() => expect(screen.queryByRole("img")).toBeNull());
    expect(server.sent("PUT /admin/training/guide/examples")[0]?.body).toEqual({
      kind: "thin_crack",
      pictureId: "p1",
      isShown: false,
    });
  });

  it("adds the picture that is being marked, and says when the guide is full", async () => {
    const choices = {
      mostBoxes: 1,
      smallestSide: 0.1,
      dangers: [],
      lookalikes: [],
      lights: [],
      weathers: [],
      hindrances: [],
    };
    const server = start(["pictures.mark", "pictures.settle"])
      .on("GET /admin/training/choices", () => choices)
      .on("POST /admin/training/take", () => ({
        picture: { id: "p1", origin: "Team", takenAt: "2027-01-01T00:00:00Z", marking: null },
        waiting: 1,
      }))
      .on("POST /admin/training/give-back", () => undefined)
      .on("GET /admin/training/pictures/p1/file", () => new Response("a"));
    const user = await open("/marking");
    await user.click(await screen.findByRole("button", { name: "Take the next picture" }));
    await user.selectOptions(await screen.findByLabelText("Use as an example of"), "Thin crack");
    await user.click(screen.getByRole("button", { name: "Add to the picture guide" }));
    expect(await screen.findByText("The picture is in the guide now.")).toBeVisible();
    expect(server.sent("PUT /admin/training/guide/examples")[0]?.body).toEqual({
      kind: "thin_crack",
      pictureId: "p1",
      isShown: true,
    });

    server.on(
      "PUT /admin/training/guide/examples",
      () => new Refusal(409, { code: "training.guide_full", details: { limit: 6 } }),
    );
    await user.click(screen.getByRole("button", { name: "Add to the picture guide" }));
    expect(await screen.findByText(/at most 6 pictures of one kind/)).toBeVisible();
    expect(screen.queryByText("The picture is in the guide now.")).toBeNull();
  });
});
