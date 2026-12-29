import { useState } from "react";
import type { MapPlace, MapPoint } from "@/shared/map/adapter.ts";
import type { DangerDetails } from "./dangers.ts";

export interface Pin {
  latitude: string;
  longitude: string;
  direction: string;
  isBothDirections: boolean;
}

const decimals = 6;

export const emptyPin: Pin = { latitude: "", longitude: "", direction: "", isBothDirections: false };

export const pinOf = ({ place, direction }: DangerDetails): Pin => ({
  latitude: String(place.latitude),
  longitude: String(place.longitude),
  direction: direction === null ? "" : String(direction),
  isBothDirections: direction === null,
});

export const numberOf = (text: string | undefined) => (text?.trim() ? Number(text) : null);

export function usePins(first: Pin[] = []) {
  const [pins, setPins] = useState(first);
  const [active, setActive] = useState(0);

  const change = (index: number, changes: Partial<Pin>) =>
    setPins((before) => before.map((pin, at) => (at === index ? { ...pin, ...changes } : pin)));

  return {
    pins,
    active,
    setActive,
    change,
    start: (first: Pin[]) => {
      setPins(first);
      setActive(Math.max(first.length - 1, 0));
    },
    add: (pin: Pin) => {
      setPins([...pins, pin]);
      setActive(pins.length);
    },
    remove: (index: number) => {
      setPins(pins.filter((_, at) => at !== index));
      setActive(active > index || active === pins.length - 1 ? active - 1 : active);
    },
    moveActive: ({ latitude, longitude }: MapPlace) =>
      change(active, { latitude: latitude.toFixed(decimals), longitude: longitude.toFixed(decimals) }),
  };
}

export type Pins = ReturnType<typeof usePins>;

export const showPins = (pins: Pin[], title: string): MapPoint[] =>
  pins.flatMap((pin, index) => {
    const latitude = numberOf(pin.latitude);
    const longitude = numberOf(pin.longitude);
    return latitude === null || longitude === null
      ? []
      : [
          {
            id: `pin-${index}`,
            latitude,
            longitude,
            title,
            look: "pin",
            direction: pin.isBothDirections ? null : numberOf(pin.direction),
          },
        ];
  });
