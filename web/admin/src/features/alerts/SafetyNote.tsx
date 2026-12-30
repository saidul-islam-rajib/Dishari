import { useTexts } from "@/shared/texts.ts";
import { Notice } from "@/shared/ui/basics.tsx";
import type { SafetyQuestion } from "./alerts.ts";

const answerText = ({ answer, seenAt }: SafetyQuestion) => {
  if (answer) {
    return `dashboard.safety_answer.${answer}` as const;
  }

  return seenAt ? "dashboard.safety_silent" : "dashboard.safety_not_seen";
};

export function SafetyNote({ question }: { question: SafetyQuestion }) {
  const { write } = useTexts();
  const texts = [
    question.isCustomer ? "dashboard.safety_customer" : "dashboard.safety_rider",
    `dashboard.safety_reason.${question.reason}` as const,
    answerText(question),
  ] as const;

  return (
    <Notice tone={question.answer === "Okay" ? "good" : "bad"}>
      {texts.map((text) => write(text)).join(" ")}
    </Notice>
  );
}
