import cameras from "@config/other-cameras.json";
import kinds from "@config/upload-kinds.json";
import { useQuery } from "@tanstack/react-query";
import { useEffect, useMemo, useState } from "react";
import type { PageOf } from "@/shared/api.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { usePublicSettings } from "@/shared/publicSettings.ts";
import { readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import {
  Button,
  type Column,
  Loaded,
  Notice,
  Page,
  Problems,
  showMoment,
  Table,
} from "@/shared/ui/basics.tsx";
import { Chooser, Field, FilePicker } from "@/shared/ui/form.tsx";
import { findPlace, findShiftHours, type RoutePoint, readGpx } from "./route.ts";
import { type Mark, sendFilm } from "./sendFilm.ts";
import { readFacts } from "./videoTime.ts";

const second = 1000;
const minute = 60 * second;
const megabyte = 1024 * 1024;
const fromFile = "file";

interface OwnRide {
  id: string;
  startedAt: string;
}

interface RideRoute extends OwnRide {
  points: (Omit<RoutePoint, "at"> & { atMs: number })[];
  bumps: Omit<Mark, "id">[];
}

interface Route {
  points: RoutePoint[];
  bumps: Omit<Mark, "id">[];
}

const toField = (at: number) =>
  new Date(at - new Date(at).getTimezoneOffset() * minute)
    .toISOString()
    .slice(0, "2027-01-01T00:00:00".length);

const showLength = (ms: number) =>
  `${Math.floor(ms / minute)}:${((ms % minute) / second).toFixed(1).padStart("00.0".length, "0")}`;

export function FilmsPage() {
  const { write } = useTexts();
  const [turn, setTurn] = useState(0);
  const [sent, setSent] = useState<number>();

  return (
    <Page title={write("dashboard.films")}>
      {sent === undefined ? (
        <NewFilm key={turn} onSent={setSent} />
      ) : (
        <>
          <Notice tone="good">{write("dashboard.film_sent", { count: sent })}</Notice>
          <Button
            onClick={() => {
              setSent(undefined);
              setTurn(turn + 1);
            }}
          >
            {write("dashboard.film_next")}
          </Button>
        </>
      )}
    </Page>
  );
}

function NewFilm({ onSent }: { onSent: (marks: number) => void }) {
  const { write } = useTexts();
  const [file, setFile] = useState<File>();
  const [route, setRoute] = useState<Route>();

  return (
    <>
      <FilePicker
        label={write("dashboard.film_video")}
        help={write("dashboard.film_video_help")}
        accept={kinds.Video}
        onChoose={setFile}
      />
      <RoutePicker onChoose={setRoute} />
      {file && route && (
        <Film key={`${file.name} ${route.points[0]?.at}`} file={file} route={route} onSent={onSent} />
      )}
    </>
  );
}

function RoutePicker({ onChoose }: { onChoose: (route: Route | undefined) => void }) {
  const { write, language } = useTexts();
  const [source, setSource] = useState("");
  const [problem, setProblem] = useState<unknown>();
  const rides = useQuery({
    queryKey: ["evidence", "own-rides"],
    queryFn: () => readEvidence<PageOf<OwnRide>>("/rides"),
  });

  async function use(read: () => Promise<Route>) {
    setProblem(undefined);
    onChoose(undefined);

    try {
      onChoose(await read());
    } catch (error) {
      setProblem(error);
    }
  }

  async function readRide(id: string): Promise<Route> {
    const { startedAt, points, bumps } = await readEvidence<RideRoute>(`/rides/${id}`);
    const start = Date.parse(startedAt);
    return {
      points: points.map(({ atMs, ...point }) => ({ ...point, at: start + atMs })),
      bumps: bumps.map((bump) => ({ ...bump, atMs: start + bump.atMs })),
    };
  }

  function choose(next: string) {
    setSource(next);

    if (next && next !== fromFile) {
      void use(() => readRide(next));
    } else {
      onChoose(undefined);
    }
  }

  return (
    <Loaded query={rides}>
      {({ items }) => (
        <>
          <Chooser
            label={write("dashboard.film_route")}
            value={source}
            onChoose={choose}
            choices={[
              { value: "", label: write("dashboard.film_route_choose") },
              { value: fromFile, label: write("dashboard.film_route_file") },
              ...items.map(({ id, startedAt }) => ({
                value: id,
                label: write("dashboard.film_route_ride", { at: showMoment(startedAt, language) }),
              })),
            ]}
          />
          {source === fromFile && (
            <FilePicker
              label={write("dashboard.film_gpx")}
              accept={[".gpx"]}
              onChoose={(gpx) => use(async () => ({ points: readGpx(await gpx.text()), bumps: [] }))}
            />
          )}
          <Problems error={problem} />
        </>
      )}
    </Loaded>
  );
}

function Film({ file, route, onSent }: { file: File; route: Route; onSent: (marks: number) => void }) {
  const { write } = useTexts();
  const address = useMemo(() => URL.createObjectURL(file), [file]);
  const facts = useQuery({
    queryKey: ["film", address],
    queryFn: () => readFacts(file),
  });
  const [length, setLength] = useState<number>();
  const [isShown, setIsShown] = useState(true);
  const [now, setNow] = useState(0);

  useEffect(() => () => URL.revokeObjectURL(address), [address]);

  return (
    <>
      {isShown ? (
        <div className="files">
          <video
            src={address}
            aria-label={file.name}
            controls
            muted
            playsInline
            onLoadedMetadata={(event) => setLength(Math.round(event.currentTarget.duration * second))}
            onTimeUpdate={(event) => setNow(Math.round(event.currentTarget.currentTime * second))}
            onError={() => setIsShown(false)}
          />
        </div>
      ) : (
        <Notice tone="bad">{write("dashboard.film_not_shown")}</Notice>
      )}
      <Loaded query={facts}>
        {({ filmedAt, length: written }) => {
          const known = written ?? length;
          return (
            known !== undefined && (
              <FilmWork
                file={file}
                route={route}
                filmedAt={filmedAt}
                length={known}
                now={now}
                onSent={onSent}
              />
            )
          );
        }}
      </Loaded>
    </>
  );
}

interface FilmWorkProps {
  file: File;
  route: Route;
  filmedAt: number | null;
  length: number;
  now: number;
  onSent: (marks: number) => void;
}

function FilmWork({ file, route, filmedAt, length, now, onSent }: FilmWorkProps) {
  const { write } = useTexts();
  const first = route.points[0] as RoutePoint;
  const shift = filmedAt === null ? undefined : findShiftHours(route.points, filmedAt, filmedAt + length);
  const [startedAt, setStartedAt] = useState(
    filmedAt === null ? first.at : filmedAt + (shift ?? 0) * 60 * minute,
  );
  const [ids] = useState(() => ({ rideId: crypto.randomUUID(), uploadId: crypto.randomUUID() }));
  const [marks, setMarks] = useState<Mark[]>([]);
  const [progress, setProgress] = useState<number>();
  const [problem, setProblem] = useState<unknown>();
  const settings = usePublicSettings();
  const place = findPlace(route.points, startedAt + now);
  const isOnRoute = findShiftHours(route.points, startedAt, startedAt + length) === 0;
  const canMark = place !== undefined && place.speed >= cameras.leastSpeed;
  const carried = route.bumps
    .map((bump) => ({ ...bump, id: `ride-${bump.atMs}`, atMs: bump.atMs - startedAt }))
    .filter(({ atMs }) => atMs >= 0 && atMs <= length);
  const [removed, setRemoved] = useState<string[]>([]);
  const all = [...carried, ...marks]
    .filter(({ id }) => !removed.includes(id))
    .sort((one, next) => one.atMs - next.atMs);
  const start = useMemo(() => ({ latitude: first.latitude, longitude: first.longitude }), [first]);
  const title = write("dashboard.film_place");
  const pins = place
    ? [{ id: "film", latitude: place.latitude, longitude: place.longitude, title, look: "pin" as const }]
    : [];

  function mark(startsDown: boolean) {
    if (canMark) {
      const id = crypto.randomUUID();
      setMarks([...marks, { id, atMs: now, speed: place.speed, strength: 0, startsDown, shape: [] }]);
    }
  }

  async function send() {
    const megabytes = Number(settings.data?.["uploads.part_mb"]);
    setProblem(undefined);
    setProgress(0);

    try {
      await sendFilm(
        { ...ids, file, startedAt, length, route: route.points, marks: all },
        megabytes * megabyte,
        setProgress,
      );
      onSent(all.length);
    } catch (error) {
      setProblem(error);
      setProgress(undefined);
    }
  }

  const columns: Column<Mark>[] = [
    { title: "dashboard.film_moment", show: (one) => showLength(one.atMs) },
    {
      title: "dashboard.film_kind",
      show: (one) => write(one.startsDown ? "dashboard.film_hole" : "dashboard.film_breaker"),
    },
    {
      title: "dashboard.film_remove",
      show: (one) => (
        <Button
          look="plain"
          aria-label={write("dashboard.film_mark_remove", { at: showLength(one.atMs) })}
          onClick={() => setRemoved([...removed, one.id])}
        >
          {write("dashboard.film_remove")}
        </Button>
      ),
    },
  ];

  return (
    <>
      {filmedAt === null && <Notice tone="bad">{write("dashboard.film_no_time")}</Notice>}
      {Boolean(shift) && (
        <Notice tone="good">{write("dashboard.film_shifted", { hours: Math.abs(shift ?? 0) })}</Notice>
      )}
      <Field
        name="startedAt"
        type="datetime-local"
        step={1}
        label={write("dashboard.film_start")}
        help={write("dashboard.film_start_help")}
        value={toField(startedAt)}
        onChange={(value) => value && setStartedAt(new Date(value).getTime())}
      />
      {!isOnRoute && <Notice tone="bad">{write("dashboard.film_not_on_route")}</Notice>}
      <MapView points={pins} start={start} />
      {isOnRoute && !place && <p className="help">{write("dashboard.film_no_place")}</p>}
      <section aria-label={write("dashboard.film_marks")} className="group">
        <h2>{write("dashboard.film_marks")}</h2>
        <p className="help">{write("dashboard.film_marks_help")}</p>
        <div className="actions">
          <Button look="plain" disabled={!canMark} onClick={() => mark(true)}>
            {write("dashboard.film_mark_hole")}
          </Button>
          <Button look="plain" disabled={!canMark} onClick={() => mark(false)}>
            {write("dashboard.film_mark_breaker")}
          </Button>
        </div>
        <Table
          label={write("dashboard.film_marks")}
          rows={all}
          columns={columns}
          keyOf={(one) => one.id}
          empty="dashboard.film_no_marks"
        />
      </section>
      <Problems error={problem} />
      {progress === undefined ? (
        <Button disabled={!isOnRoute || all.length === 0 || !settings.data} onClick={send}>
          {write("dashboard.film_send")}
        </Button>
      ) : (
        <p role="status">{write("dashboard.film_sending", { percent: Math.round(progress * 100) })}</p>
      )}
    </>
  );
}
