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
  send: (values: FormValues, data: FormData) => Promise<unknown>;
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
    Boolean(
      problem.field &&
        [problem.field, lastPart(problem.field)].some((name) => form.current?.elements.namedItem(name)),
    );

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

    const data = new FormData(event.currentTarget);
    setIsSending(true);
    setProblems([]);

    try {
      await send(Object.fromEntries(data) as FormValues, data);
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
    .filter((problem) => problem.field && [problem.field, lastPart(problem.field)].includes(name))
    .map((problem) => explain(problem, write));
}

interface FieldProps {
  name: string;
  label: string;
  help?: string | undefined;
  type?: "text" | "password" | "tel" | "number" | "datetime-local" | "date" | "time";
  value?: string | undefined;
  autoComplete?: string;
  isLong?: boolean;
  choices?: { value: string; label: string }[];
  suggestions?: string[];
  step?: number;
  onChange?: (value: string) => void;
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
  step,
  onChange,
}: FieldProps) {
  const id = useId();
  const problems = useProblems(name);
  const notes = [help && `${id}-help`, problems.length > 0 && `${id}-problem`].filter(Boolean).join(" ");
  const shared = {
    id,
    name,
    ...(onChange
      ? { value, onChange: (event: { target: { value: string } }) => onChange(event.target.value) }
      : { defaultValue: value }),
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
          step={step ?? "any"}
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

interface ChooserProps {
  label: string;
  value: string;
  choices: { value: string; label: string }[];
  onChoose: (value: string) => void;
}

export function Chooser({ label, value, choices, onChoose }: ChooserProps) {
  const id = useId();

  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <select id={id} value={value} onChange={(event) => onChoose(event.target.value)}>
        {choices.map((choice) => (
          <option key={choice.value} value={choice.value}>
            {choice.label}
          </option>
        ))}
      </select>
    </div>
  );
}

interface FilePickerProps {
  label: string;
  help?: string;
  accept: string[];
  name?: string;
  onChoose?: (file: File) => void;
}

export function FilePicker({ label, help, accept, name = "", onChoose }: FilePickerProps) {
  const id = useId();
  const problems = useProblems(name);
  const notes = [help && `${id}-help`, problems.length > 0 && `${id}-problem`].filter(Boolean).join(" ");

  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <input
        id={id}
        type="file"
        name={name || undefined}
        accept={accept.join(",")}
        aria-invalid={problems.length > 0}
        aria-describedby={notes || undefined}
        onChange={(event) => {
          const [file] = event.target.files ?? [];

          if (file) {
            onChoose?.(file);
          }
        }}
      />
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

export function ReasonField() {
  const { write } = useTexts();
  return (
    <Field name="reason" label={write("dashboard.reason")} help={write("dashboard.reason_help")} isLong />
  );
}

interface CheckProps {
  name: string;
  label: string;
  help?: string;
  isChecked?: boolean;
  onChange?: (isChecked: boolean) => void;
}

export function Check({ name, label, help, isChecked = false, onChange }: CheckProps) {
  const id = useId();

  return (
    <div className="field">
      <label className="check">
        <input
          type="checkbox"
          name={name}
          value="true"
          aria-describedby={help && id}
          {...(onChange
            ? { checked: isChecked, onChange: (event) => onChange(event.target.checked) }
            : { defaultChecked: isChecked })}
        />
        {label}
      </label>
      {help && (
        <p id={id} className="help">
          {help}
        </p>
      )}
    </div>
  );
}

interface ChecksProps {
  name: string;
  label: string;
  choices: { value: string; label: string }[];
  chosen?: string[];
}

export function Checks({ name, label, choices, chosen = [] }: ChecksProps) {
  const id = useId();
  const problems = useProblems(name);

  return (
    <fieldset aria-describedby={problems.length > 0 ? id : undefined}>
      <legend>{label}</legend>
      {choices.map((choice) => (
        <label key={choice.value} className="check">
          <input
            type="checkbox"
            name={name}
            value={choice.value}
            defaultChecked={chosen.includes(choice.value)}
            aria-invalid={problems.length > 0}
          />
          {choice.label}
        </label>
      ))}
      {problems.length > 0 && (
        <p id={id} className="problem">
          {problems.join(" ")}
        </p>
      )}
    </fieldset>
  );
}

export function Labelled({ id, label, children }: { id: string; label: string; children: ReactNode }) {
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {children}
    </div>
  );
}

interface SearchProps {
  label: string;
  value: string;
  onChange: (value: string) => void;
}

export function Search({ label, value, onChange }: SearchProps) {
  const id = useId();

  return (
    <Labelled id={id} label={label}>
      <input id={id} type="search" value={value} onChange={(event) => onChange(event.target.value)} />
    </Labelled>
  );
}

interface TickProps {
  label: string;
  isChecked: boolean;
  onChange: () => void;
  isOne?: boolean;
  name?: string;
}

export function Tick({ label, isChecked, onChange, isOne = false, name }: TickProps) {
  return (
    <label className="check">
      <input type={isOne ? "radio" : "checkbox"} name={name} checked={isChecked} onChange={onChange} />
      {label}
    </label>
  );
}
