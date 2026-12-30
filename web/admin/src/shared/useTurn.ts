import { useCallback, useEffect, useRef, useState } from "react";
import { findProblems } from "./api.ts";
import { callEvidence } from "./session.ts";

interface TurnOptions<T> {
  path: string;
  lostCode: string;
  keepEvery: number;
  idOf: (turn: T) => string | undefined;
}

export function useTurn<T>({ path, lostCode, keepEvery, idOf }: TurnOptions<T>) {
  const [turn, setTurn] = useState<T>();
  const [error, setError] = useState<unknown>();
  const [isTaking, setIsTaking] = useState(false);
  const held = useRef<string>(undefined);
  const readId = useRef(idOf);

  const show = useCallback((next: T | undefined) => {
    held.current = next && readId.current(next);
    setTurn(next);
  }, []);

  const take = useCallback(async () => {
    setIsTaking(true);
    setError(undefined);

    try {
      show(await callEvidence<T>("POST", `${path}/take`, {}));
    } catch (problem) {
      show(undefined);
      setError(problem);
    } finally {
      setIsTaking(false);
    }
  }, [show, path]);

  const isLost = useCallback(
    (id: string, problem: unknown) => {
      const lost = findProblems(problem).some(({ code }) => code === lostCode);

      if (lost && held.current === id) {
        show(undefined);
        setError(problem);
      }

      return lost;
    },
    [show, lostCode],
  );

  const giveBack = useCallback(async () => {
    const id = held.current;
    show(undefined);

    if (id) {
      await callEvidence("POST", `${path}/give-back`, { id }).catch(() => undefined);
    }
  }, [show, path]);

  const id = turn && idOf(turn);

  useEffect(() => {
    if (!id) {
      return;
    }

    const timer = setInterval(
      () => callEvidence("POST", `${path}/keep`, { id }).catch((problem: unknown) => isLost(id, problem)),
      keepEvery,
    );
    return () => clearInterval(timer);
  }, [id, isLost, path, keepEvery]);

  useEffect(
    () => () => {
      if (held.current) {
        void callEvidence("POST", `${path}/give-back`, { id: held.current }).catch(() => undefined);
      }
    },
    [path],
  );

  return { turn, error, isTaking, take, giveBack, isLost };
}
