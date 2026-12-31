import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { describe, expect, it, vi } from "vitest";
import { ApiError } from "@/shared/api.ts";
import { Button, type Column, Dialog, Moment, Since, Table } from "@/shared/ui/basics.tsx";
import { Field, Form } from "@/shared/ui/form.tsx";
import { Icon, Sign } from "@/shared/ui/Icon.tsx";
import { dangerIcon } from "@/shared/ui/icons.ts";
import { Help, OnOff, RowCard, TextButton } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";

const columns: Column<string>[] = [{ title: "dashboard.name", show: (row) => row }];

function WithDialog() {
  const [isOpen, setIsOpen] = useState(false);

  return (
    <>
      <Button onClick={() => setIsOpen(true)}>open</Button>
      {isOpen && (
        <Dialog title="Sure?" onClose={() => setIsOpen(false)}>
          <Button onClick={() => setIsOpen(false)}>close</Button>
        </Dialog>
      )}
    </>
  );
}

describe("an icon", () => {
  it("is not read aloud, and a danger sign is", () => {
    const { container } = render(
      <>
        <Icon name="map" />
        <Sign type="pothole" name="Pothole" />
      </>,
    );

    expect(screen.getAllByRole("img")).toEqual([screen.getByRole("img", { name: "Pothole" })]);
    expect(container.querySelectorAll("svg.icon path").length).toBeGreaterThan(0);
  });

  it("exists for a danger that nobody has drawn yet", () => {
    expect(dangerIcon("fallen_tree")).toBe("circle-alert");
  });
});

describe("a card in a row", () => {
  it("is named by its title and shows what it is given", () => {
    render(
      <RowCard
        title="SMS"
        about={<Help>Text message</Help>}
        state={<OnOff isOn={false} />}
        actions={<TextButton onClick={() => {}}>Change</TextButton>}
      />,
    );

    const card = screen.getByRole("article", { name: "SMS" });
    expect(card).toHaveTextContent("Text message");
    expect(card).toHaveTextContent("Off");
    expect(screen.getByRole("button", { name: "Change" })).toBeVisible();
  });
});

describe("a table", () => {
  it("shows its rows with headings", () => {
    render(
      <Table
        label="People"
        rows={["Amina", "ক".repeat(200)]}
        columns={columns}
        keyOf={(row) => row}
        empty="dashboard.no_permissions"
      />,
    );

    expect(screen.getByRole("columnheader", { name: "Name" })).toBeVisible();
    expect(screen.getAllByRole("row")).toHaveLength(3);
  });

  it("says when it is empty", () => {
    render(
      <Table
        label="People"
        rows={[]}
        columns={columns}
        keyOf={(row) => row}
        empty="dashboard.no_permissions"
      />,
    );

    expect(screen.queryByRole("table")).toBeNull();
    expect(screen.getByText(/You have no roles yet/)).toBeVisible();
  });
});

describe("a dialog", () => {
  it("returns to the button that opened it", async () => {
    render(<WithDialog />);
    await userEvent.click(screen.getByRole("button", { name: "open" }));
    expect(screen.getByRole("dialog", { name: "Sure?" })).toBeVisible();

    await userEvent.click(screen.getByRole("button", { name: "close" }));

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(screen.getByRole("button", { name: "open" })).toHaveFocus();
  });

  it("closes with the escape key", async () => {
    render(<WithDialog />);
    await userEvent.click(screen.getByRole("button", { name: "open" }));

    screen.getByRole("dialog").dispatchEvent(new Event("cancel", { cancelable: true }));

    await vi.waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  });
});

describe("loading", () => {
  it("shows waiting, then a problem with another try", async () => {
    const refetch = vi.fn();
    const { rerender } = render(
      <Loaded query={{ data: undefined, error: null, refetch }}>{() => "ready"}</Loaded>,
    );
    expect(screen.getByRole("status")).toHaveTextContent("Loading");

    rerender(
      <Loaded
        query={{ data: undefined, error: new ApiError(500, [{ code: "request.unexpected" }]), refetch }}
      >
        {() => "ready"}
      </Loaded>,
    );
    await userEvent.click(screen.getByRole("button", { name: "Try again" }));

    expect(refetch).toHaveBeenCalledOnce();
  });
});

describe("a form", () => {
  it("sends every kind of field once, even when pressed twice", async () => {
    let finish = () => {};
    const send = vi.fn(
      () =>
        new Promise<void>((resolve) => {
          finish = resolve;
        }),
    );
    render(
      <Form action="dashboard.continue" send={send}>
        <Field
          name="kind"
          label="Kind"
          choices={[
            { value: "a", label: "A" },
            { value: "b", label: "B" },
          ]}
        />
        <Field name="note" label="Note" isLong />
        <Field name="group" label="Group" suggestions={["one", "two"]} />
      </Form>,
    );
    await userEvent.selectOptions(screen.getByLabelText("Kind"), "b");
    await userEvent.type(screen.getByLabelText("Note"), "hello");
    await userEvent.type(screen.getByLabelText("Group"), "one");

    await userEvent.dblClick(screen.getByRole("button", { name: "Continue" }));
    finish();

    expect(send).toHaveBeenCalledExactlyOnceWith(
      { kind: "b", note: "hello", group: "one" },
      expect.any(FormData),
    );
  });

  it("can be cancelled", async () => {
    const cancel = vi.fn();
    render(
      <Form action="dashboard.continue" send={async () => {}} onCancel={cancel}>
        <Field name="note" label="Note" />
      </Form>,
    );

    await userEvent.click(screen.getByRole("button", { name: "Cancel" }));

    expect(cancel).toHaveBeenCalledOnce();
  });
});

describe("Moment", () => {
  const thisYear = new Date().getFullYear();

  it.each([
    [new Date(2020, 0, 2, 0, 5, 9), false, "2 January 2020, 12:05 am"],
    [new Date(2020, 11, 31, 12, 0, 9), true, "31 December 2020, 12:00:09 pm"],
    [new Date(thisYear, 5, 1, 18, 17, 0), false, "1 June, 6:17 pm"],
  ])("shows %s", (at, isExact, text) => {
    render(<Moment at={at.toISOString()} isExact={isExact} />);
    expect(screen.getByText(text)).toHaveAttribute("datetime", at.toISOString());
  });

  it("never counts below zero when the clocks differ", () => {
    render(<Since at={new Date(Date.now() + 60_000).toISOString()} text="dashboard.open_for" />);
    expect(screen.getByRole("timer")).toHaveTextContent("Open for 0:00");
  });
});
