import waiting from "@config/waiting.json";
import { Component, type ReactNode, useEffect, useState } from "react";
import { ApiError, explain, findProblems } from "../api.ts";
import { type TextKey, useTexts } from "../texts.ts";
import { Button, Notice, Problems, showMoment } from "./basics.tsx";
import { Icon } from "./Icon.tsx";
import type { IconName } from "./icons.ts";

const second = 1000;
const general = "request.";
const noAnswer = 0;
const closed = 403;
const missing = 404;
const firstServerFault = 500;

interface StandProps {
  icon: IconName;
  title?: string;
  help: string;
  tone?: "warn" | "quiet";
  children?: ReactNode;
}

export function Stand({ icon, title, help, tone = "warn", children }: StandProps) {
  return (
    <section className="stand">
      <span className={`stand-sign ${tone}`}>
        <Icon name={icon} size="large" />
      </span>
      {title && <h2>{title}</h2>}
      <p>{help}</p>
      {children && <div className="actions">{children}</div>}
    </section>
  );
}

function useAfter(seconds: number) {
  const [isOver, setIsOver] = useState(false);

  useEffect(() => {
    const timer = setTimeout(() => setIsOver(true), seconds * second);
    return () => clearTimeout(timer);
  }, [seconds]);

  return isOver;
}

export function Loading() {
  const { write } = useTexts();
  const hasShapes = useAfter(waiting.shapesAfterSeconds);
  const isSlow = useAfter(waiting.slowSeconds);

  return (
    <div className="waiting">
      <p role="status" className="loading">
        {write(isSlow ? "dashboard.slow" : "dashboard.loading")}
      </p>
      {hasShapes && (
        <div className="bones" aria-hidden="true">
          <span />
          <span />
          <span />
          <span />
        </div>
      )}
    </div>
  );
}

interface Fault {
  icon: IconName;
  title: TextKey;
  help: TextKey;
}

const faults: Record<number, Fault> = {
  [noAnswer]: {
    icon: "wifi-off",
    title: "dashboard.no_connection_title",
    help: "dashboard.no_connection",
  },
  [closed]: { icon: "lock", title: "dashboard.closed_page", help: "dashboard.closed_page_help" },
  [missing]: { icon: "file-question-mark", title: "dashboard.gone", help: "dashboard.gone_help" },
};

const ownFault: Fault = {
  icon: "cloud-off",
  title: "dashboard.not_loaded",
  help: "dashboard.not_loaded_help",
};

const findFault = (error: unknown) =>
  error instanceof ApiError
    ? (faults[error.status] ?? (error.status >= firstServerFault ? ownFault : undefined))
    : ownFault;

export function Failed({ error, onAgain }: { error: unknown; onAgain: () => unknown }) {
  const { write } = useTexts();
  const fault = findFault(error);
  const own = findProblems(error).filter(({ code }) => !code.startsWith(general));
  const help =
    own.length > 0 ? own.map((problem) => explain(problem, write)).join(" ") : fault && write(fault.help);
  const again = (
    <Button look="plain" icon="refresh-cw" onClick={() => onAgain()}>
      {write("dashboard.try_again")}
    </Button>
  );

  return fault && help ? (
    <div role="alert">
      <Stand icon={fault.icon} title={write(fault.title)} help={help}>
        {again}
      </Stand>
    </div>
  ) : (
    <>
      <Problems error={error} />
      {again}
    </>
  );
}

export interface Reading<T> {
  data: T | undefined;
  error: unknown;
  refetch: () => unknown;
  dataUpdatedAt?: number;
  fetchStatus?: "fetching" | "paused" | "idle";
  isFetchNextPageError?: boolean;
}

const isOffline = ({ error, fetchStatus }: Reading<unknown>) =>
  fetchStatus === "paused" || (error instanceof ApiError && error.status === noAnswer);

const offline = new ApiError(noAnswer, [{ code: "dashboard.no_connection" }]);

function OldCopy({ query }: { query: Reading<unknown> }) {
  const { write } = useTexts();
  const moment = showMoment(new Date(query.dataUpdatedAt ?? 0).toISOString(), write);

  return (
    <Notice tone="warn">
      <p>{write(isOffline(query) ? "dashboard.old_copy" : "dashboard.old_copy_fault", { moment })}</p>
      {isOffline(query) && <p>{write("dashboard.old_copy_help")}</p>}
      <Button look="plain" icon="refresh-cw" onClick={() => query.refetch()}>
        {write("dashboard.try_now")}
      </Button>
    </Notice>
  );
}

export function Loaded<T>({ query, children }: { query: Reading<T>; children: (data: T) => ReactNode }) {
  if (query.data !== undefined) {
    const isOld =
      Boolean(query.dataUpdatedAt) &&
      ((Boolean(query.error) && !query.isFetchNextPageError) || query.fetchStatus === "paused");

    return (
      <>
        {isOld && <OldCopy query={query} />}
        {children(query.data)}
      </>
    );
  }

  if (query.error || query.fetchStatus === "paused") {
    return <Failed error={query.error ?? offline} onAgain={query.refetch} />;
  }

  return <Loading />;
}

interface GuardProps {
  children: ReactNode;
  place: string;
}

export class Safe extends Component<GuardProps, { brokenAt: string | undefined }> {
  override state: { brokenAt: string | undefined } = { brokenAt: undefined };

  static getDerivedStateFromError() {
    return { brokenAt: window.location.pathname };
  }

  override componentDidUpdate(before: GuardProps) {
    if (before.place !== this.props.place && this.state.brokenAt !== undefined) {
      this.setState({ brokenAt: undefined });
    }
  }

  override render() {
    return this.state.brokenAt === undefined ? (
      this.props.children
    ) : (
      <Broken onAgain={() => this.setState({ brokenAt: undefined })} />
    );
  }
}

function Broken({ onAgain }: { onAgain: () => void }) {
  const { write } = useTexts();

  return (
    <div role="alert">
      <Stand icon="cloud-off" title={write("dashboard.broken")} help={write("dashboard.broken_help")}>
        <Button look="plain" icon="refresh-cw" onClick={onAgain}>
          {write("dashboard.try_again")}
        </Button>
      </Stand>
    </div>
  );
}
