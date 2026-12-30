import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { FakeServer, open, Refusal } from "@/testing/server.tsx";
import { type Marking, type MarkingChoices, nothingMarked, type TrainingPicture } from "./marking.ts";

const choice = (key: string, name: string) => ({ key, texts: { en: { name } } });

const choices: MarkingChoices = {
  mostBoxes: 2,
  smallestSide: 0.01,
  dangers: [choice("pothole", "Pothole")],
  lookalikes: [choice("shadow", "Shadow")],
  lights: [choice("day", "Day"), choice("night", "Night")],
  weathers: [choice("dry", "Dry")],
  hindrances: [choice("glare", "Glare")],
};

const picture = (id: string): TrainingPicture => ({
  id,
  origin: "Team",
  takenAt: "2027-01-01T00:00:00Z",
  marking: null,
});

const marks: Marking = {
  ...nothingMarked,
  boxes: [{ type: "pothole", left: 0.1, top: 0.1, width: 0.2, height: 0.2 }],
  light: "day",
  weather: "dry",
};

function start(pictures: string[], permission = "pictures.mark") {
  const waiting = [...pictures];
  return new FakeServer([permission])
    .on("GET /admin/training/choices", () => choices)
    .on("POST /admin/training/take", () => {
      const id = waiting.shift();
      return { picture: id ? picture(id) : null, waiting: id ? waiting.length + 1 : 0 };
    })
    .on("POST /admin/training/give-back", () => undefined)
    .on("POST /admin/training/keep", () => undefined)
    .on("POST /admin/training/mark", () => picture("a"))
    .on("GET /admin/training/pictures/a/file", () => new Response("a"))
    .on("GET /admin/training/pictures/b/file", () => new Response("b"));
}

async function take() {
  const user = await open("/marking");
  await user.click(await screen.findByRole("button", { name: "Take the next picture" }));
  return user;
}

const board = async () => {
  const found = await screen.findByRole("group", { name: "Picture to mark" });
  found.getBoundingClientRect = () => new DOMRect(100, 100, 1000, 500);
  return found;
};

beforeEach(() => {
  vi.spyOn(Element.prototype, "setPointerCapture").mockImplementation(() => undefined);
  vi.stubGlobal(
    "URL",
    Object.assign(URL, { createObjectURL: vi.fn(() => "blob:shown"), revokeObjectURL: vi.fn() }),
  );
});

afterEach(() => vi.useRealTimers());

describe("the marking of pictures", () => {
  it("sends a box that was drawn with the mouse and keeps the light for the next picture", async () => {
    const server = start(["a", "b"]);
    const user = await take();
    const shown = await board();

    fireEvent.pointerDown(shown, { clientX: 200, clientY: 150, pointerType: "mouse", button: 0 });
    fireEvent.pointerMove(shown, { clientX: 300, clientY: 200, pointerType: "mouse" });
    fireEvent.pointerUp(shown, { clientX: 400, clientY: 250, pointerType: "mouse" });
    expect(await screen.findByRole("button", { name: "1. Pothole" })).toBeInTheDocument();
    await user.selectOptions(screen.getByLabelText("Type of box 1"), "Shadow");
    await user.selectOptions(screen.getByLabelText("Light"), "Night");
    await user.selectOptions(screen.getByLabelText("Weather"), "Dry");
    await user.click(screen.getByLabelText("Glare"));
    await user.click(screen.getByRole("button", { name: "Save the marks" }));

    await waitFor(() => expect(server.sent("POST /admin/training/take")).toHaveLength(2));
    expect(server.sent("POST /admin/training/mark")[0]?.body).toEqual({
      id: "a",
      answer: "Seen",
      boxes: [{ type: "shadow", left: 0.1, top: 0.1, width: 0.2, height: 0.2 }],
      light: "night",
      weather: "dry",
      hindrances: ["glare"],
    });
    expect(await screen.findByText("Boxes: 0")).toBeVisible();
    expect(screen.getByLabelText("Light")).toHaveValue("night");
  });

  it("works with the keyboard alone", async () => {
    const server = start(["a"]);
    const user = await take();
    await board();
    await user.click(screen.getByRole("button", { name: "Add a box" }));
    screen.getByRole("button", { name: "1. Pothole" }).focus();
    await user.keyboard("{ArrowLeft}{ArrowDown}{Shift>}{ArrowRight}{ArrowUp}{/Shift}{Enter}a");
    await user.click(screen.getByRole("button", { name: "Save the marks" }));

    await waitFor(() => expect(server.sent("POST /admin/training/mark")).toHaveLength(1));
    expect(server.sent("POST /admin/training/mark")[0]?.body).toMatchObject({
      boxes: [{ type: "pothole", left: 0.39, top: 0.41, width: 0.21, height: 0.19 }],
    });
  });

  it("ignores a tiny box and a finger that only scrolls", async () => {
    start(["a"]);
    const user = await take();
    const shown = await board();
    const draw = (pointerType: string, to: number) => {
      fireEvent.pointerDown(shown, { clientX: 200, clientY: 200, pointerType, button: 0 });
      fireEvent.pointerUp(shown, { clientX: to, clientY: to, pointerType });
    };

    draw("mouse", 201);
    draw("touch", 400);
    expect(screen.getByText("Boxes: 0")).toBeVisible();

    await user.click(screen.getByRole("button", { name: "Draw with a finger" }));
    fireEvent.pointerDown(shown, { clientX: 200, clientY: 200, pointerType: "touch", button: 0 });
    fireEvent.pointerCancel(shown);
    expect(screen.getByText("Boxes: 0")).toBeVisible();
    draw("touch", 400);
    expect(screen.getByText("Boxes: 1")).toBeVisible();
    expect(screen.getByRole("button", { name: "Draw with a finger" })).toHaveAttribute(
      "aria-pressed",
      "false",
    );
  });

  it("removes boxes and stops at the most boxes", async () => {
    start(["a"]);
    const user = await take();
    await board();
    const add = screen.getByRole("button", { name: "Add a box" });
    await user.click(add);
    await user.click(add);
    await user.click(add);
    expect(screen.getByText("Boxes: 2")).toBeVisible();

    await user.click(screen.getByRole("button", { name: "Remove 1. Pothole" }));
    screen.getByRole("button", { name: "1. Pothole" }).focus();
    await user.keyboard("{Delete}");
    expect(screen.getByText("Boxes: 0")).toBeVisible();
    expect(screen.getByRole("button", { name: "Save: nothing here" })).toBeVisible();
  });

  it("can enlarge the picture", async () => {
    start(["a"]);
    const user = await take();
    const shown = await board();
    await user.selectOptions(screen.getByLabelText("Size of the picture"), "4×");
    expect(shown.closest(".picture-boxes")).toHaveAttribute("data-zoom", "4");
  });

  it("says when a person can't tell, and when nothing is left", async () => {
    const server = start(["a"]);
    const user = await take();
    await user.click(await screen.findByRole("button", { name: "I can't tell" }));

    expect(await screen.findByRole("heading", { name: "No picture is waiting" })).toHaveFocus();
    expect(server.sent("POST /admin/training/mark")[0]?.body).toMatchObject({
      answer: "CantTell",
      boxes: [],
    });
  });

  it("keeps the boxes when the answer is refused and lets go when the time is over", async () => {
    const server = start(["a"]).on(
      "POST /admin/training/mark",
      () => new Refusal(400, { code: "training.unknown_name", field: "light" }),
    );
    const user = await take();
    await user.click(await screen.findByRole("button", { name: "Add a box" }));
    await user.click(screen.getByRole("button", { name: "Save the marks" }));
    expect(await screen.findByText("Choose one of the listed names.")).toBeVisible();
    expect(screen.getByText("Boxes: 1")).toBeVisible();

    server.on("POST /admin/training/mark", () => new Refusal(409, { code: "training.not_held" }));
    await user.click(screen.getByRole("button", { name: "Save the marks" }));
    expect(await screen.findByText("Your time for this picture is over. Take the next one.")).toBeVisible();
    expect(screen.queryByText("Boxes: 1")).not.toBeInTheDocument();
  });

  it("gives a picture back", async () => {
    const server = start(["a"]);
    const user = await take();
    await user.click(await screen.findByRole("button", { name: "Give it back" }));
    expect(await screen.findByRole("button", { name: "Take the next picture" })).toBeVisible();
    expect(server.sent("POST /admin/training/give-back")[0]?.body).toEqual({ id: "a" });
  });
});

describe("different marks", () => {
  const unsure: Marking = { ...nothingMarked, answer: "CantTell" };

  function startSettling() {
    let rows = [{ picture: picture("a"), first: marks, second: unsure }];
    return start([], "pictures.settle")
      .on("GET /admin/training/disagreements", () => ({ items: rows, hasMore: false }))
      .on("GET /admin/training/disagreements/a/file", () => new Response("a"))
      .on("POST /admin/training/settle", () => {
        rows = [];
        return picture("a");
      });
  }

  it("end with one decision and a reason", async () => {
    const server = startSettling();
    const user = await open("/disagreements");
    await user.click(await screen.findByRole("button", { name: "Look and decide" }));
    expect(await screen.findByText("Boxes: 1")).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Show the second marks" }));
    expect(await screen.findByText(/This person couldn't tell/)).toBeVisible();
    await user.click(screen.getByRole("button", { name: "Show the first marks" }));
    await user.click(await screen.findByRole("button", { name: "Save the marks" }));
    const dialog = screen.getByRole("dialog");
    await user.type(within(dialog).getByLabelText("Reason"), "Clear edge");
    await user.click(within(dialog).getByRole("button", { name: "Save the marks" }));

    expect(await screen.findByText("Nothing is waiting for you.")).toBeVisible();
    expect(server.sent("POST /admin/training/settle")[0]?.body).toEqual({
      ...marks,
      id: "a",
      reason: "Clear edge",
    });
  });
});
