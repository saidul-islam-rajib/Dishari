import type { TextKey } from "../texts.ts";

export interface MapPoint {
  id: string;
  latitude: number;
  longitude: number;
  title: string;
}

export interface MapSetUp {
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
