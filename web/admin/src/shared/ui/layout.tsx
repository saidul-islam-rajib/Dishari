import { type ReactNode, useId } from "react";
import { Link } from "react-router";
import { type TextKey, useTexts } from "../texts.ts";
import { Icon, type IconName } from "./Icon.tsx";

interface Inside {
  children: ReactNode;
}

export const Actions = ({ children }: Inside) => <div className="actions">{children}</div>;

export const Toolbar = ({ children }: Inside) => <div className="toolbar">{children}</div>;

export const Filters = ({ children }: Inside) => <search className="filters">{children}</search>;

export const Fields = ({ children }: Inside) => <div className="filters">{children}</div>;

export function Help({ children, role }: Inside & { role?: "status" }) {
  return (
    <p className="help" role={role}>
      {children}
    </p>
  );
}

export const Aside = ({ children }: Inside) => <span className="help">{children}</span>;

export const Wrong = ({ children }: Inside) => <span className="problem">{children}</span>;

export const Empty = ({ children }: Inside) => (
  <div className="empty">
    <Icon name="info" />
    <p>{children}</p>
  </div>
);

interface GroupProps extends Inside {
  title: string;
  help?: string;
  actions?: ReactNode;
}

export function Group({ title, help, actions, children }: GroupProps) {
  return (
    <section className="group" aria-label={title}>
      <div className="group-head">
        <h2>{title}</h2>
        {actions && <Actions>{actions}</Actions>}
      </div>
      {help && <Help>{help}</Help>}
      {children}
    </section>
  );
}

export function Card({ title, children }: Inside & { title: string }) {
  return (
    <section className="card" aria-label={title}>
      <h2>{title}</h2>
      {children}
    </section>
  );
}

interface RowCardProps {
  title: string;
  sign?: ReactNode;
  about?: ReactNode;
  state?: ReactNode;
  actions?: ReactNode;
}

export function RowCard({ title, sign, about, state, actions }: RowCardProps) {
  return (
    <article className="card row-card" aria-label={title}>
      <div className="row-card-name">
        {sign}
        <div>
          <h3>{title}</h3>
          {about}
        </div>
      </div>
      <div>{state}</div>
      {actions && <Actions>{actions}</Actions>}
    </article>
  );
}

export type Tone = "quiet" | "good" | "warn" | "bad" | "info";

export function Badge({ tone = "quiet", icon, children }: Inside & { tone?: Tone; icon?: IconName }) {
  return (
    <span className={`badge ${tone}`}>
      {icon && <Icon name={icon} size="small" />}
      {children}
    </span>
  );
}

export interface ShownFact {
  title: TextKey;
  value: ReactNode;
}

export function Facts({ facts }: { facts: ShownFact[] }) {
  const { write } = useTexts();

  return (
    <dl className="facts">
      {facts.map(({ title, value }) => (
        <div key={title}>
          <dt>{write(title)}</dt>
          <dd>{value}</dd>
        </div>
      ))}
    </dl>
  );
}

export function Gallery({ label, children }: Inside & { label: string }) {
  return (
    <ul className="files" aria-label={label}>
      {children}
    </ul>
  );
}

export function Tiles({ children }: Inside) {
  return <ul className="tiles">{children}</ul>;
}

export function Steps({ children }: Inside) {
  return <ol className="steps">{children}</ol>;
}

export function Split({ children, side }: Inside & { side: ReactNode }) {
  return (
    <div className="split">
      <div>{children}</div>
      <div>{side}</div>
    </div>
  );
}

interface TextButtonProps extends Inside {
  onClick: () => void;
  label?: string;
}

export function TextButton({ onClick, label, children }: TextButtonProps) {
  return (
    <button type="button" className="link" aria-label={label} onClick={onClick}>
      {children}
    </button>
  );
}

export function Alone({ children }: Inside) {
  const { write } = useTexts();

  return (
    <div className="alone">
      <Brand name={write("dashboard.title")} />
      <main className="alone-card">{children}</main>
    </div>
  );
}

export function Brand({ name }: { name: string }) {
  return (
    <strong className="brand">
      <svg className="brand-mark" viewBox="0 0 40 40" aria-hidden="true">
        <rect
          className="brand-back"
          x="6.5"
          y="6.5"
          width="27"
          height="27"
          rx="5"
          transform="rotate(45 20 20)"
        />
        <path d="M14.5 28 18.8 11h2.4l4.3 17h-3.7l-.5-3.5h-2.600l-.5 3.500z" />
      </svg>
      <span>{name}</span>
    </strong>
  );
}

export const PlainList = ({ children }: Inside) => <ul className="plain-list">{children}</ul>;

export const Codes = ({ children }: Inside) => <ul className="codes">{children}</ul>;

export function ButtonLink({ to, children }: Inside & { to: string }) {
  return (
    <Link className="button main" to={to}>
      {children}
    </Link>
  );
}

export function OnOff({ isOn }: { isOn: boolean }) {
  const { write } = useTexts();
  return <Badge tone={isOn ? "good" : "quiet"}>{write(isOn ? "dashboard.on" : "dashboard.off")}</Badge>;
}

export function Side({ head, button, children }: Inside & { head: ReactNode; button: ReactNode }) {
  return (
    <div className="side">
      <div className="side-head">
        {head}
        {button}
      </div>
      {children}
    </div>
  );
}

const lettersShown = 2;

const shorten = (name: string) =>
  name
    .split(/\s+/)
    .flatMap((word) => [...word].slice(0, 1))
    .slice(0, lettersShown)
    .join("");

export function Person({ name = "" }: { name?: string | undefined }) {
  return (
    <span className="person">
      {name && (
        <span className="avatar" aria-hidden="true">
          {shorten(name)}
        </span>
      )}
      <span>{name}</span>
    </span>
  );
}

interface TileProps {
  to: string;
  icon: IconName;
  title: string;
  help: string;
}

export function Tile({ to, icon, title, help }: TileProps) {
  const id = useId();

  return (
    <li>
      <Link className="tile" to={to} aria-labelledby={`${id}-title`} aria-describedby={`${id}-help`}>
        <Icon name={icon} size="large" />
        <span>
          <strong id={`${id}-title`}>{title}</strong>
          <span id={`${id}-help`} className="help">
            {help}
          </span>
        </span>
      </Link>
    </li>
  );
}
