import { afterEach, expect, it, vi } from "vitest";
import { saveFile } from "./saveFile.ts";

afterEach(() => vi.useRealTimers());

it("saves the content under its name and lets go of it afterwards", () => {
  vi.useFakeTimers();
  const revokeObjectURL = vi.fn();
  const createObjectURL = vi.fn(() => "blob:kept");
  vi.stubGlobal("URL", Object.assign(URL, { createObjectURL, revokeObjectURL }));
  const saved: string[] = [];
  vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
    saved.push(this.download, this.href);
  });
  const content = new Blob(["a"]);

  saveFile(content, "set-1.zip");

  expect(createObjectURL).toHaveBeenCalledWith(content);
  expect(saved).toEqual(["set-1.zip", "blob:kept"]);
  expect(revokeObjectURL).not.toHaveBeenCalled();
  vi.runAllTimers();
  expect(revokeObjectURL).toHaveBeenCalledWith("blob:kept");
});
