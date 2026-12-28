import { useState } from "react";
import type { TextKey } from "./texts.ts";

const chosenSize = "text-size";

export const textSizes: { scale: string; title: TextKey }[] = [
  { scale: "100%", title: "dashboard.text_normal" },
  { scale: "125%", title: "dashboard.text_large" },
  { scale: "150%", title: "dashboard.text_larger" },
  { scale: "200%", title: "dashboard.text_largest" },
];

const normal = "100%";

function readTextSize() {
  const kept = localStorage.getItem(chosenSize);
  return textSizes.some(({ scale }) => scale === kept) && kept ? kept : normal;
}

export function showTextSize(scale = readTextSize()) {
  document.documentElement.style.fontSize = scale;
}

export function useTextSize() {
  const [size, setSize] = useState(readTextSize);

  function choose(scale: string) {
    localStorage.setItem(chosenSize, scale);
    showTextSize(scale);
    setSize(scale);
  }

  return [size, choose] as const;
}
