import {
  createContext,
  type FormEvent,
  type ReactNode,
  useContext,
  useEffect,
  useId,
  useRef,
  useState,
} from "react";
import { explain, findProblems, type Problem } from "../api.ts";
import { type TextKey, useTexts } from "../texts.ts";
import { Button, Notice } from "./basics.tsx";

const FormProblems = createContext<Problem[]>([]);

export type FormValues = Record<string, string>;

interface FormProps {
  send: (values: FormValues) => Promise<unknown>;
  action: TextKey;
  children: ReactNode;
  isDangerous?: boolean;
  onCancel?: () => void;
}

export function Form({ send, action, children, isDangerous = false, onCancel }: FormProps) {
  const { write } = useTexts();
  const form = useRef<HTMLFormElement>(null);
  const [problems, setProblems] = useState<Problem[]>([]);
  const [isSending, setIsSending] = useState(false);
  const isShownByField = (problem: Problem) =>
    Boolean(problem.field && form.current?.elements.namedItem(lastPart(problem.field)));

  useEffect(() => {
    if (problems.length > 0) {
      form.current?.querySelector<HTMLElement>("[aria-invalid=true], [role=alert]")?.focus();
    }
  }, [problems]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (isSending) {
      return;
    }

    const values = Object.fromEntries(new FormData(event.currentTarget)) as FormValues;
    setIsSending(true);
    setProblems([]);

    try {
      await send(values);
    } catch (error) {
      setProblems(findProblems(error));
    } finally {
      setIsSending(false);
    }
  }

  return (
    <form ref={form} onSubmit={submit} noValidate className="form">
      <FormProblems value={problems}>
        {problems
          .filter((problem) => !isShownByField(problem))
          .map((problem) => (
            <Notice key={problem.code} tone="bad">
              {explain(problem, write)}
            </Notice>
          ))}
        {children}
        <div className="actions">
          <Button type="submit" look={isDangerous ? "danger" : "main"} isBusy={isSending}>
            {write(action)}
          </Button>
          {onCancel && (
            <Button onClick={onCancel} look="plain">
              {write("dashboard.cancel")}
            </Button>
          )}
        </div>
      </FormProblems>
    </form>
  );
}

const lastPart = (field: string) => field.split(".").at(-1) ?? field;

export function useProblems(name: string) {
  const { write } = useTexts();
  return useContext(FormProblems)
    .filter((problem) => problem.field && lastPart(problem.field) === name)
    .map((problem) => explain(problem, write));
}

interface FieldProps {
  name: string;
  label: string;
  help?: string | undefined;
  type?: "text" | "password" | "tel" | "number" | "datetime-local";
  value?: string | undefined;
  autoComplete?: string;
  isLong?: boolean;
  choices?: { value: string; label: string }[];
  suggestions?: string[];
}

export function Field({
  name,
  label,
  help,
  type = "text",
  value = "",
  autoComplete = "off",
  isLong = false,
  choices,
  suggestions,
}: FieldProps) {
  const id = useId();
  const problems = useProblems(name);
  const notes = [help && `${id}-help`, problems.length > 0 && `${id}-problem`].filter(Boolean).join(" ");
  const shared = {
    id,
    name,
    defaultValue: value,
    "aria-invalid": problems.length > 0,
    ...(notes && { "aria-describedby": notes }),
  };

  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {choices ? (
        <select {...shared}>
          {choices.map((choice) => (
            <option key={choice.value} value={choice.value}>
              {choice.label}
            </option>
          ))}
        </select>
      ) : isLong ? (
        <textarea {...shared} rows={3} />
      ) : (
        <input
          {...shared}
          type={type}
          autoComplete={autoComplete}
          step="any"
          list={suggestions && `${id}-list`}
        />
      )}
      {suggestions && (
        <datalist id={`${id}-list`}>
          {suggestions.map((suggestion) => (
            <option key={suggestion} value={suggestion} />
          ))}
        </datalist>
      )}
      {help && (
        <p id={`${id}-help`} className="help">
          {help}
        </p>
      )}
      {problems.length > 0 && (
        <p id={`${id}-problem`} className="problem">
          {problems.join(" ")}
        </p>
      )}
    </div>
  );
}
