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

URL.createObjectURL = () => `blob:${crypto.randomUUID()}`;
URL.revokeObjectURL = () => undefined;

HTMLElement.prototype.scrollIntoView ??= () => undefined;

beforeEach(async () => {
  localStorage.clear();
  await startTexts();
});

afterEach(() => {
  cleanup();
  texts.off("languageChanged");
});
