import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach, beforeEach } from "vitest";
import { startTexts, texts } from "@/shared/texts.ts";

HTMLDialogElement.prototype.showModal ??= function showModal(this: HTMLDialogElement) {
  this.open = true;
};
HTMLDialogElement.prototype.close ??= function close(this: HTMLDialogElement) {
  this.open = false;
};

HTMLElement.prototype.scrollIntoView ??= () => undefined;

beforeEach(async () => {
  localStorage.clear();
  await startTexts();
});

afterEach(() => {
  cleanup();
  texts.off("languageChanged");
});
