import "./letters.css";
import "./style.css";
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter } from "react-router";
import { App } from "./App.tsx";
import { showDesign } from "./shared/design.ts";
import { startSession } from "./shared/session.ts";
import { showTextSize } from "./shared/textSize.ts";
import { startTexts } from "./shared/texts.ts";

showDesign();
showTextSize();
await startTexts();
createRoot(document.getElementById("root") as HTMLElement).render(
  <StrictMode>
    <BrowserRouter>
      <App />
    </BrowserRouter>
  </StrictMode>,
);
await startSession();
