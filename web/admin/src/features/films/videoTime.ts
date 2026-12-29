const headerBytes = 16;
const factBytes = 32;
const secondsFrom1904To1970 = 2_082_844_800;
const second = 1000;

interface Box {
  name: string;
  start: number;
  end: number;
}

const readView = async (file: Blob, start: number, bytes: number) =>
  new DataView(await file.slice(start, start + bytes).arrayBuffer());

async function findBox(file: Blob, name: string, from: number, to: number): Promise<Box | undefined> {
  let start = from;

  while (start + headerBytes <= to) {
    const view = await readView(file, start, headerBytes);
    const short = view.getUint32(0);
    const bytes = short === 1 ? Number(view.getBigUint64(8)) : short || to - start;
    const found = String.fromCharCode(...[4, 5, 6, 7].map((at) => view.getUint8(at)));

    if (found === name) {
      return { name, start: start + (short === 1 ? headerBytes : headerBytes / 2), end: start + bytes };
    }

    if (bytes < headerBytes / 2) {
      return undefined;
    }

    start += bytes;
  }

  return undefined;
}

export interface FilmFacts {
  filmedAt: number | null;
  length: number | null;
}

export async function readFacts(file: Blob): Promise<FilmFacts> {
  const movie = await findBox(file, "moov", 0, file.size);
  const header = movie && (await findBox(file, "mvhd", movie.start, movie.end));

  if (!header || header.end - header.start < factBytes) {
    return { filmedAt: null, length: null };
  }

  const view = await readView(file, header.start, factBytes);
  const isLong = view.getUint8(0) === 1;
  const seconds = isLong ? Number(view.getBigUint64(4)) : view.getUint32(4);
  const ticksASecond = view.getUint32(isLong ? 20 : 12);
  const ticks = isLong ? Number(view.getBigUint64(24)) : view.getUint32(16);
  return {
    filmedAt: seconds > secondsFrom1904To1970 ? (seconds - secondsFrom1904To1970) * second : null,
    length: ticks > 0 && ticksASecond > 0 ? Math.round((ticks / ticksASecond) * second) : null,
  };
}
