import type { TextKey } from "../texts.ts";

export interface MapPoint {
  id: string;
  latitude: number;
  longitude: number;
  title: string;
  type?: string;
  look: "loud" | "quiet" | "pin";
  direction?: number | null;
}

export interface MapLine {
  id: string;
  points: MapPlace[];
  title: string;
  look: "known" | "chosen" | "quiet";
}

export interface MapPlace {
  latitude: number;
  longitude: number;
}

export interface MapActions {
  onChoose: (id: string) => void;
  onLine: (id: string) => void;
  onPlace: (place: MapPlace) => void;
}

export interface MapSetUp extends MapActions {
  element: HTMLElement;
  latitude: number;
  longitude: number;
  zoom: number;
  key: string;
  language: string;
  title: string;
  onProblem: (problem: TextKey) => void;
}

export interface ShownMap {
  showPoints: (points: MapPoint[]) => void;
  showLines: (lines: MapLine[]) => void;
  remove: () => void;
}

export type MapAdapter = (setUp: MapSetUp) => Promise<ShownMap>;

export class MapProblem extends Error {
  readonly text: TextKey;

  constructor(text: TextKey) {
    super(text);
    this.text = text;
  }
}
