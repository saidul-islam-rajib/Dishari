import { type KeyboardEvent, type PointerEvent, useId, useRef, useState } from "react";
import { type Box, boxBetween, growBox, isLargeEnough, moveBox } from "./boxes.ts";
import { useBlobAddress } from "./Media.tsx";

export interface NamedBox extends Box {
  id: string;
  name: string;
}

export const zooms = ["1", "2", "4"] as const;

export type Zoom = (typeof zooms)[number];

interface PictureBoxesProps {
  picture: Blob;
  name: string;
  help: string;
  zoom: Zoom;
  boxes: NamedBox[];
  chosen: string | undefined;
  smallestSide: number;
  isDrawing: boolean;
  onChoose: (id: string) => void;
  onDraw: (box: Box) => void;
  onChange: (id: string, box: Box) => void;
  onRemove: (id: string) => void;
}

const step = 0.01;
const unknownSize = { width: 1600, height: 900 };
const numberShare = 28;

const ways: Record<string, [number, number]> = {
  ArrowLeft: [-step, 0],
  ArrowRight: [step, 0],
  ArrowUp: [0, -step],
  ArrowDown: [0, step],
};

export function PictureBoxes({
  picture,
  name,
  help,
  zoom,
  boxes,
  chosen,
  smallestSide,
  isDrawing,
  onChoose,
  onDraw,
  onChange,
  onRemove,
}: PictureBoxesProps) {
  const address = useBlobAddress(picture);
  const helpId = useId();
  const board = useRef<SVGSVGElement>(null);
  const start = useRef<[number, number]>(undefined);
  const [size, setSize] = useState(unknownSize);
  const [draft, setDraft] = useState<Box>();

  function find({ clientX, clientY }: PointerEvent): [number, number] {
    const { left, top, width, height } = (board.current as SVGSVGElement).getBoundingClientRect();
    return [(clientX - left) / width, (clientY - top) / height];
  }

  function begin(event: PointerEvent<SVGSVGElement>) {
    if (event.button === 0 && (isDrawing || event.pointerType === "mouse")) {
      event.currentTarget.setPointerCapture(event.pointerId);
      start.current = find(event);
    }
  }

  function follow(event: PointerEvent) {
    if (start.current) {
      setDraft(boxBetween(start.current, find(event)));
    }
  }

  function finish(event: PointerEvent) {
    const box = start.current && boxBetween(start.current, find(event));
    stop();

    if (box && isLargeEnough(box, smallestSide)) {
      onDraw(box);
    }
  }

  function stop() {
    start.current = undefined;
    setDraft(undefined);
  }

  function press(event: KeyboardEvent, box: NamedBox) {
    const way = ways[event.key];

    if (way) {
      event.preventDefault();
      onChange(box.id, event.shiftKey ? growBox(box, ...way, smallestSide) : moveBox(box, ...way));
    } else if (event.key === "Delete" || event.key === "Backspace") {
      event.preventDefault();
      onRemove(box.id);
    } else if (event.key === "Enter" || event.key === " ") {
      event.preventDefault();
      onChoose(box.id);
    }
  }

  return (
    <div className="picture-boxes" data-zoom={zoom} data-drawing={isDrawing}>
      <div>
        {address && (
          <img
            src={address}
            alt={name}
            draggable={false}
            onLoad={({ currentTarget: { naturalWidth, naturalHeight } }) =>
              setSize(naturalWidth ? { width: naturalWidth, height: naturalHeight } : unknownSize)
            }
          />
        )}
        <p id={helpId} hidden>
          {help}
        </p>
        <svg
          ref={board}
          viewBox={`0 0 ${size.width} ${size.height}`}
          role="group"
          aria-label={name}
          onPointerDown={begin}
          onPointerMove={follow}
          onPointerUp={finish}
          onPointerCancel={stop}
        >
          {boxes.map((box, index) => (
            <g
              key={box.id}
              role="button"
              tabIndex={0}
              className={box.id === chosen ? "box chosen" : "box"}
              aria-pressed={box.id === chosen}
              aria-label={box.name}
              aria-describedby={helpId}
              onFocus={() => onChoose(box.id)}
              onKeyDown={(event) => press(event, box)}
            >
              <Outline box={box} size={size} />
              <text x={box.left * size.width} y={box.top * size.height} fontSize={size.width / numberShare}>
                {index + 1}
              </text>
            </g>
          ))}
          {draft && <Outline box={draft} size={size} />}
        </svg>
      </div>
    </div>
  );
}

const Outline = ({ box, size }: { box: Box; size: typeof unknownSize }) => (
  <rect
    className="outline"
    x={box.left * size.width}
    y={box.top * size.height}
    width={box.width * size.width}
    height={box.height * size.height}
  />
);
